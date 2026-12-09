using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using TestingDataFactory.Api.Controllers.Extensions;
using TestingDataFactory.Api.Controllers.Request;
using TestingDataFactory.Api.Controllers.Response;
using TestingDataFactory.Api.Datasets;
using TestingDataFactory.Core.Specifications.Diagnostics;
using TestingDataFactory.Projects;

namespace TestingDataFactory.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/datasets")]
public sealed class DatasetGenerationController(
    DatasetArchive archive, DatasetObjectStorage storage, ProjectService projects) : ControllerBase
{
    private const int MaxFileBytes = 20 * 1024 * 1024;

    [HttpPost("generate")]
    [Consumes("application/json")]
    [RequestSizeLimit(5 * 1024 * 1024)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Generate([FromBody] GenerateDatasetRequest request, CancellationToken token)
    {
        var userId = User.GetRequiredUserId();
        if (!await projects.ExistsAsync(userId, request.ProjectId, token))
            return ProjectNotFound();

        var prepared = PreparedDataset.Prepare(request.Specification, request.Format);
        if (prepared.Generation is not { } generated || prepared.Format is not { } format)
            return InvalidSpecification(prepared.Diagnostics);

        var zip = format == "csv" && prepared.TableCount > 1;
        var (contentType, fileName) = format == "json"
            ? ("application/json", "dataset.json")
            : zip ? ("application/zip", "dataset.zip") : ("text/csv; charset=utf-8", "dataset.csv");

        await using var file = new FileBufferingWriteStream(memoryThreshold: 128 * 1024, bufferLimit: MaxFileBytes);
        try
        {
            if (format == "json")
                await generated.WriteJsonAsync(file, token);
            else if (zip)
                await generated.WriteCsvZipAsync(file, token);
            else
                await generated.WriteCsvAsync(file, token);
        }
        catch (InvalidOperationException exception) when (!token.IsCancellationRequested)
        {
            return BadRequest(ErrorResponse.Create(ErrorCode.ValidationError, exception.Message));
        }
        catch (IOException) when (!token.IsCancellationRequested)
        {
            return BadRequest(ErrorResponse.Create(ErrorCode.ValidationError,
                "Не удалось подготовить файл. Уменьшите объём данных. Максимальный размер файла — 20 МБ."));
        }

        var seed = generated.Seed!.Value;
        if (storage.Enabled)
        {
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            await using var upload = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None,
                bufferSize: 64 * 1024, FileOptions.Asynchronous | FileOptions.DeleteOnClose);

            await file.DrainBufferAsync(upload, token);
            upload.Position = 0;
            var id = await archive.SaveAsync(userId, request.ProjectId, format, fileName, contentType, seed, upload, token);
            upload.Position = 0;

            WriteDownloadHeaders(contentType, fileName, upload.Length, seed);
            Response.Headers["X-Dataset-Id"] = id.ToString();
            await upload.CopyToAsync(Response.Body, token);
        }
        else
        {
            WriteDownloadHeaders(contentType, fileName, file.Length, seed);
            await file.DrainBufferAsync(Response.Body, token);
        }

        return new EmptyResult();
    }

    /// <summary>Возвращает все сохранённые датасеты проекта, начиная с новых.</summary>
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<IReadOnlyList<DatasetArtifactResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<DatasetArtifactResponse>>> List(
        [FromQuery] Guid projectId, CancellationToken token)
    {
        if (!ModelState.IsValid || projectId == Guid.Empty)
            return BadRequest(ErrorResponse.Create(ErrorCode.ValidationError, "Укажите корректный ID проекта."));

        var userId = User.GetRequiredUserId();
        if (!await projects.ExistsAsync(userId, projectId, token))
            return ProjectNotFound();

        return Ok(await archive.ListAsync(userId, projectId, token));
    }

    /// <summary>Скачивает сохранённый файл датасета. Доступен только владельцу.</summary>
    [HttpGet("{id:guid}/download")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Download(Guid id, CancellationToken token)
    {
        var artifact = await archive.FindAsync(User.GetRequiredUserId(), id, token);
        if (artifact is null)
            return DatasetNotFound();

        using var stored = await storage.OpenAsync(artifact, token);
        if (stored is null)
            return DatasetNotFound();

        WriteDownloadHeaders(artifact.ContentType, artifact.FileName, stored.ContentLength, artifact.Seed);
        Response.Headers["X-Dataset-Id"] = artifact.Id.ToString();
        await stored.ResponseStream.CopyToAsync(Response.Body, token);
        return new EmptyResult();
    }

    private void WriteDownloadHeaders(string contentType, string fileName, long contentLength, int seed)
    {
        Response.ContentType = contentType;
        Response.ContentLength = contentLength;
        Response.Headers.ContentDisposition = $"attachment; filename=\"{fileName}\"";
        Response.Headers.CacheControl = "no-store";
        Response.Headers["X-Generation-Seed"] = seed.ToString(CultureInfo.InvariantCulture);
    }

    private NotFoundObjectResult DatasetNotFound() =>
        NotFound(ErrorResponse.Create(ErrorCode.DatasetNotFound, "Датасет не найден"));

    private NotFoundObjectResult ProjectNotFound() =>
        NotFound(ErrorResponse.Create(ErrorCode.ProjectNotFound, "Проект не найден"));

    private BadRequestObjectResult InvalidSpecification(IReadOnlyList<SpecificationDiagnostic> diagnostics)
    {
        if (diagnostics is [{ Code: "DATASET_FORMAT_REQUIRED" or "DATASET_SIZE_LIMIT" } diagnostic])
            return BadRequest(ErrorResponse.Create(ErrorCode.ValidationError, diagnostic.Message));

        var fields = diagnostics.GroupBy(diagnostic => diagnostic.Path, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => string.Join(" ", group.Select(diagnostic => diagnostic.Message)),
                StringComparer.Ordinal);
        return BadRequest(ErrorResponse.Create(ErrorCode.ValidationError, "Проверьте спецификацию.", fields));
    }

}

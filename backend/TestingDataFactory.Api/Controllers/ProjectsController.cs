using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TestingDataFactory.Api.Controllers.Extensions;
using TestingDataFactory.Api.Controllers.Request;
using TestingDataFactory.Api.Controllers.Response;
using TestingDataFactory.Projects;

namespace TestingDataFactory.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/projects")]
[Produces("application/json")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ProjectsController(ProjectService projects) : ControllerBase
{
    private const int MaxRequestBytes = 5 * 1024 * 1024;

    /// <summary>Начинает чат с запроса ИИ или загруженной спецификации.</summary>
    [HttpPost("chat")]
    [RequestSizeLimit(4 * MaxRequestBytes)]
    public async Task<ActionResult<ProjectSummary>> CreateChat(
        [FromBody] CreateChatRequest request, CancellationToken cancellationToken)
    {
        var project = await projects.CreateAsync(User.GetRequiredUserId(), ToSnapshot(request),
            cancellationToken, request.Prompt?.Trim(), request.FileName);
        return CreatedAtAction(nameof(GetChat), new { id = project.Id },
            new ProjectSummary(project.Id, project.Name, project.UpdatedAt, true));
    }

    /// <summary>Возвращает историю чата с версиями спецификации и статусами задач.</summary>
    [HttpGet("{id:guid}/chat")]
    public async Task<ActionResult<ProjectChat>> GetChat(Guid id, CancellationToken cancellationToken)
    {
        var chat = await projects.GetChatAsync(User.GetRequiredUserId(), id, cancellationToken);
        return chat is null ? ProjectNotFound() : Ok(chat);
    }

    /// <summary>Отправляет уточнение для последней версии из чата.</summary>
    [HttpPost("{id:guid}/chat")]
    public async Task<IActionResult> SendPrompt(
        Guid id, [FromBody] ChatPromptRequest request, CancellationToken cancellationToken)
    {
        var sent = await projects.SendPromptAsync(User.GetRequiredUserId(), id,
            request.ExpectedRevision, request.Prompt.Trim(), cancellationToken);
        return sent ? Accepted() : ProjectNotFound();
    }

    /// <summary>Создаёт проект с первым снимком конструктора.</summary>
    [HttpPost]
    [Consumes("application/json")]
    [RequestSizeLimit(MaxRequestBytes)]
    [ProducesResponseType<ProjectResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult<ProjectResponse>> Create(
        [FromBody] SaveProjectRequest request, CancellationToken cancellationToken)
    {
        var project = await projects.CreateAsync(User.GetRequiredUserId(), ToSnapshot(request), cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = project.Id }, ToResponse(project));
    }

    /// <summary>Возвращает карточки проектов пользователя, начиная с недавно изменённых.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ProjectSummary>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<IReadOnlyList<ProjectSummary>>> List(CancellationToken cancellationToken) =>
        Ok(await projects.ListAsync(User.GetRequiredUserId(), cancellationToken));

    /// <summary>Возвращает полный снимок проекта его владельцу.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<ProjectResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProjectResponse>> Get(Guid id, CancellationToken cancellationToken)
    {
        var project = await projects.FindAsync(User.GetRequiredUserId(), id, cancellationToken);
        return project is null ? ProjectNotFound() : Ok(ToResponse(project));
    }

    /// <summary>Заменяет снимок проекта, если его ревизия совпадает с ожидаемой.</summary>
    [HttpPut("{id:guid}")]
    [Consumes("application/json")]
    [RequestSizeLimit(4 * MaxRequestBytes)]
    [ProducesResponseType<ProjectResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErrorResponse>(StatusCodes.Status413PayloadTooLarge)]
    public async Task<ActionResult<ProjectResponse>> Update(
        Guid id, [FromBody] UpdateProjectRequest request, CancellationToken cancellationToken)
    {
        var project = await projects.UpdateAsync(
            User.GetRequiredUserId(), id, ToSnapshot(request), request.ExpectedRevision, cancellationToken,
            request.ChatSpecification);
        return project is null ? ProjectNotFound() : Ok(ToResponse(project));
    }

    private NotFoundObjectResult ProjectNotFound() =>
        NotFound(ErrorResponse.Create(ErrorCode.ProjectNotFound, "Проект не найден"));

    private static ProjectSnapshot ToSnapshot(SaveProjectRequest request) =>
        new(request.Name.Trim(), request.BuilderDocument, request.YamlSource, request.EditorView);

    private static ProjectResponse ToResponse(Project project) =>
        new(project.Id, project.Name, project.CreatedAt, project.UpdatedAt, project.Revision,
            project.BuilderDocument, project.YamlSource, project.EditorView);
}

using MassTransit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TestingDataFactory.Contracts;

namespace TestingDataFactory.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/enum/suggest")]
[EnableRateLimiting(RateLimitPolicies.EnumSuggestions)]
public sealed class EnumSuggestionsController(IBus bus) : ControllerBase
{
    /// <summary>Предлагает значения перечисления без изменения проекта.</summary>
    [HttpPost]
    [Consumes("application/json")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<EnumSuggestion[]>> Suggest(
        [FromBody] SuggestEnum request, CancellationToken cancellationToken)
    {
        if (!request.IsValid())
            return BadRequest(ErrorResponse.Create(ErrorCode.ValidationError,
                $"Укажите режим, запрос до {SuggestEnum.MaxPromptLength} символов и число значений от 1 до {SuggestEnum.MaxLimit}."));

        // Временный запрос отправляем сразу, вне outbox сохранения проекта.
        var client = bus.CreateRequestClient<SuggestEnum>(
            new Uri($"queue:{MessagingTopology.SuggestEnumQueue}"), RequestTimeout.After(s: 90));
        try
        {
            var response = await client.GetResponse<EnumSuggestions>(
                request with { Prompt = request.Prompt.Trim() }, cancellationToken);
            if (response.Message.Error is { } error)
                return StatusCode(502, ErrorResponse.Create(ErrorCode.EnumSuggestionsUnavailable, error));
            return Ok(response.Message.Items);
        }
        catch (RequestTimeoutException)
        {
            return StatusCode(504, ErrorResponse.Create(ErrorCode.EnumSuggestionsUnavailable,
                "Время ожидания истекло. Попробуйте ещё раз или уменьшите число значений."));
        }
        catch (RequestFaultException)
        {
            return StatusCode(502, ErrorResponse.Create(ErrorCode.EnumSuggestionsUnavailable,
                "Не удалось подобрать значения. Попробуйте позже."));
        }
    }
}

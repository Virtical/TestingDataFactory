using System.Text.Json;
using FluentValidation;

namespace TestingDataFactory.Api.Controllers.Request;

public sealed record CreateChatRequest(
    string Name, JsonElement BuilderDocument, string? YamlSource, string EditorView,
    string? Prompt, string? FileName) : SaveProjectRequest(Name, BuilderDocument, YamlSource, EditorView);

public sealed class CreateChatRequestValidator : AbstractValidator<CreateChatRequest>
{
    public CreateChatRequestValidator(IValidator<SaveProjectRequest> snapshotValidator)
    {
        Include(snapshotValidator);
        When(request => request.Prompt is not null, () =>
        {
            RuleFor(request => request.Prompt).NotEmpty().Must(prompt => !prompt!.Contains('\0'));
            RuleFor(request => request.FileName).Null();
            RuleFor(request => request.YamlSource).Null();
        }).Otherwise(() =>
        {
            RuleFor(request => request.FileName).NotEmpty().Must(name => !name!.Contains('\0'));
            RuleFor(request => request.YamlSource).NotEmpty().WithMessage("Спецификация пуста");
        });
    }
}

public sealed record ChatPromptRequest(string Prompt, long ExpectedRevision);

public sealed class ChatPromptRequestValidator : AbstractValidator<ChatPromptRequest>
{
    public ChatPromptRequestValidator()
    {
        RuleFor(request => request.Prompt).NotEmpty().WithMessage("Введите уточнение")
            .Must(prompt => !prompt.Contains('\0')).WithMessage("Текст содержит недопустимый символ");
        RuleFor(request => request.ExpectedRevision).GreaterThan(0);
    }
}

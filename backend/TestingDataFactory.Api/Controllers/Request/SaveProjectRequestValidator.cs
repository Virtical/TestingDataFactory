using System.Text.Json;
using FluentValidation;
using TestingDataFactory.Projects;

namespace TestingDataFactory.Api.Controllers.Request;

public sealed class SaveProjectRequestValidator : AbstractValidator<SaveProjectRequest>
{
    public SaveProjectRequestValidator()
    {
        RuleFor(request => request.Name)
            .NotEmpty().WithMessage("Укажите название проекта")
            .Must(name => name.Trim().Length <= Project.MaxNameLength)
            .WithMessage($"Название должно содержать не больше {Project.MaxNameLength} символов")
            .Must(name => !name.Contains('\0')).WithMessage("Название содержит недопустимый символ");

        RuleFor(request => request.BuilderDocument)
            .Must(document => document.ValueKind == JsonValueKind.Object)
            .WithMessage("Документ конструктора должен быть объектом JSON")
            .Must(document => document.TryGetProperty("schemaVersion", out var version) &&
                              version.ValueKind == JsonValueKind.Number &&
                              version.TryGetInt32(out var number) && number > 0)
            .WithMessage("Укажите положительное целое число в schemaVersion документа конструктора");

        RuleFor(request => request.YamlSource)
            .Must(source => source is null || !source.Contains('\0'))
            .WithMessage("Исходный YAML содержит недопустимый символ");

        RuleFor(request => request.EditorView)
            .Must(view => view is "builder" or "yaml")
            .WithMessage("Выберите режим builder или yaml");
    }
}

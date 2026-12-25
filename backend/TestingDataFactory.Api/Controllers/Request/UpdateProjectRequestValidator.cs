using FluentValidation;

namespace TestingDataFactory.Api.Controllers.Request;

public sealed class UpdateProjectRequestValidator : AbstractValidator<UpdateProjectRequest>
{
    public UpdateProjectRequestValidator(IValidator<SaveProjectRequest> snapshotValidator)
    {
        Include(snapshotValidator);
        RuleFor(request => request.ChatSpecification)
            .Must(source => source is null || !source.Contains('\0'))
            .WithMessage("Спецификация содержит недопустимый символ");
        RuleFor(request => request.ExpectedRevision)
            .GreaterThan(0).WithMessage("Укажите ревизию проекта, с которой началось редактирование");
    }
}

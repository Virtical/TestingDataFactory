using FluentValidation;

namespace TestingDataFactory.Api.Controllers.Request;

public sealed record GenerateDatasetRequest(Guid ProjectId, string Specification, string? Format = null)
    : ValidateDatasetGenerationRequest(Specification, Format);

public sealed class GenerateDatasetRequestValidator : AbstractValidator<GenerateDatasetRequest>
{
    public GenerateDatasetRequestValidator()
    {
        RuleFor(request => request.ProjectId).NotEmpty().WithMessage("Укажите ID проекта.");
        Include(new ValidateDatasetGenerationRequestValidator());
    }
}

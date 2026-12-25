using FluentValidation;

namespace TestingDataFactory.Api.Controllers.Request;

public record ValidateDatasetGenerationRequest(string Specification, string? Format = null);

public sealed class ValidateDatasetGenerationRequestValidator : AbstractValidator<ValidateDatasetGenerationRequest>
{
    public ValidateDatasetGenerationRequestValidator()
    {
        RuleFor(request => request.Specification).NotEmpty().WithMessage("Передайте спецификацию.");
        RuleFor(request => request.Format)
            .Must(format => format is null or "csv" or "json").WithMessage("Выберите CSV или JSON.");
    }
}

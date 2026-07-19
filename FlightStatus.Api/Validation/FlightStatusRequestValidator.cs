using FluentValidation;
using FlightStatus.Api.Models;

namespace FlightStatus.Api.Validation;

public sealed class FlightStatusRequestValidator : AbstractValidator<FlightStatusRequest>
{
    public FlightStatusRequestValidator()
    {
        RuleFor(x => x.FlightNumber)
            .NotEmpty().WithMessage("Flight number is required.");

        RuleFor(x => x.FlightNumber)
            .Matches("^(?i)[A-Z]{2}[0-9]{1,4}$").WithMessage("Flight number must be two letters followed by up to four digits.")
            .When(x => !string.IsNullOrWhiteSpace(x.FlightNumber));

        RuleFor(x => x.Date)
            .NotEmpty().WithMessage("Date is required.");

        RuleFor(x => x.Date)
            .Must(BeAValidDate).WithMessage("Date must be in yyyy-MM-dd format.")
            .When(x => !string.IsNullOrWhiteSpace(x.Date));
    }

    private static bool BeAValidDate(string? date)
    {
        return date is not null && DateOnly.TryParseExact(date, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out _);
    }
}

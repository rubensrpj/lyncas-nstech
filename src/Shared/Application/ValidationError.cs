using FluentValidation.Results;
using Nstech.Shared.Core.Results;

namespace Nstech.Shared.Application;

public sealed record ValidationError(IReadOnlyDictionary<string, string[]> Errors)
    : Error("validation", "Um ou mais campos são inválidos.", ErrorType.Validation)
{
    public static ValidationError From(ValidationResult result) => new(result.Errors
        .GroupBy(error => error.PropertyName)
        .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).ToArray()));
}

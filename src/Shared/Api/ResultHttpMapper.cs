using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Nstech.Shared.Application;
using Nstech.Shared.Core.Results;

namespace Nstech.Shared.Api;

public static class ResultHttpMapper
{
    public static Results<Ok<T>, ProblemHttpResult> ToOk<T>(this Result<T> result)
    {
        if (result.Error is { } error)
            return error.ToProblem();

        return TypedResults.Ok(result.Value);
    }

    public static ProblemHttpResult ToProblem(this Error error)
    {
        var status = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.BusinessRule => StatusCodes.Status422UnprocessableEntity,
            _ => throw new ArgumentOutOfRangeException(nameof(error))
        };

        Activity.Current?.SetTag("nstech.error.code", error.Code);

        var extensions = new Dictionary<string, object?> { ["code"] = error.Code };
        if (error is ValidationError validation)
            extensions["errors"] = validation.Errors;

        return TypedResults.Problem(statusCode: status, detail: error.Message, extensions: extensions);
    }
}

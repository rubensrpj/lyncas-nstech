using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Nstech.Shared.Core.Results;

namespace Nstech.Host;

internal static class HttpErrors
{
    internal static void AddHostErrors(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var details = context.ProblemDetails;
            details.Extensions.TryAdd("traceId", Activity.Current?.TraceId.ToString() ?? context.HttpContext.TraceIdentifier);
            details.Extensions.TryAdd("code", CodeFor(details.Status ?? context.HttpContext.Response.StatusCode));
        });
        services.AddExceptionHandler<GlobalExceptionHandler>();
    }

    internal static void UseHostStatusCodePages(this WebApplication app) =>
        app.UseStatusCodePages(context => WriteAsync(context.HttpContext, context.HttpContext.Response.StatusCode).AsTask());

    internal static ValueTask<bool> WriteAsync(HttpContext context, int status, string? code = null)
    {
        context.Response.StatusCode = status;
        var problem = new ProblemDetails { Status = status };
        if (code is not null)
            problem.Extensions.Add("code", code);

        return context.RequestServices.GetRequiredService<IProblemDetailsService>()
            .TryWriteAsync(new ProblemDetailsContext { HttpContext = context, ProblemDetails = problem });
    }

    private static string CodeFor(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "http.bad_request",
        StatusCodes.Status401Unauthorized => "auth.unauthorized",
        StatusCodes.Status403Forbidden => "auth.forbidden",
        StatusCodes.Status404NotFound => "http.not_found",
        StatusCodes.Status429TooManyRequests => "rate_limit.exceeded",
        StatusCodes.Status500InternalServerError => "internal_error",
        _ => "http.error"
    };
}

internal sealed partial class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            return true;
        }

        if (exception is BadHttpRequestException invalid)
            return await HttpErrors.WriteAsync(context, invalid.StatusCode);

        if (exception is ConcurrencyConflictException)
        {
            ConcurrencyConflict(logger);
            return await HttpErrors.WriteAsync(context, StatusCodes.Status409Conflict, "order.concurrent_update");
        }

        Unexpected(logger, exception);
        return await HttpErrors.WriteAsync(context, StatusCodes.Status500InternalServerError);
    }

    [LoggerMessage(EventId = 301, Level = LogLevel.Warning, Message = "Conflito de concorrência persistente")]
    private static partial void ConcurrencyConflict(ILogger logger);

    [LoggerMessage(EventId = 302, Level = LogLevel.Error, Message = "Erro inesperado na API")]
    private static partial void Unexpected(ILogger logger, Exception exception);
}

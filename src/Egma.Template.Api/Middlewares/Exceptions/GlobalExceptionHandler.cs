using Microsoft.AspNetCore.Diagnostics;

namespace Egma.Template.Api.Middlewares.Exceptions;

using Extensions;

[ExcludeFromCodeCoverage]
internal sealed partial class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger, IHostEnvironment environment) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var error = ToError(exception);

        if (error.Type == ErrorType.Unexpected)
        {
            LogUnexpectedError(logger, exception, httpContext.Request.Path.Value);
        }
        else
        {
            LogHandledError(logger, exception, httpContext.Request.Path.Value, error.Code);
        }

        return await ExceptionProblemDetailsWriter.WriteAsync(httpContext, exception, [error]);
    }

    private Error ToError(Exception exception) => exception switch
    {
        UnauthorizedAccessException => Error.Forbidden("Forbidden", "Access to this resource is forbidden."),
        _ => Error.Unexpected("InternalServerError", "An unexpected error has occurred", GetDevelopmentMetadata(exception))
    };

    // Exception details are only exposed to clients in local/dev environments.
    private Dictionary<string, object>? GetDevelopmentMetadata(Exception exception) =>
        environment.IsDevelopment() || environment.IsLocalhostDevelopment()
            ? new Dictionary<string, object> { ["exception"] = exception.Message }
            : null;

    [LoggerMessage(Level = LogLevel.Error, Message = "An unexpected error occurred while processing {RequestPath}")]
    private static partial void LogUnexpectedError(ILogger logger, Exception exception, string? requestPath);

    [LoggerMessage(Level = LogLevel.Warning, Message = "An error occurred while processing {RequestPath}: {ErrorCode}")]
    private static partial void LogHandledError(ILogger logger, Exception exception, string? requestPath, string errorCode);
}

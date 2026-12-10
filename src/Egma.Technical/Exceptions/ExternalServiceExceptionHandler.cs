using Microsoft.AspNetCore.Diagnostics;
using Refit;

namespace Egma.Technical.Exceptions;

public sealed partial class ExternalServiceExceptionHandler(ILogger<ExternalServiceExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var externalServiceException = exception switch
        {
            ExternalServiceException external => external,
            ApiRequestException { InnerException: ExternalServiceException external } => external,
            _ => null
        };
        if (externalServiceException is null)
        {
            return false;
        }

        var details = externalServiceException.ErrorDetails;

        LogExternalServiceError(logger, exception, httpContext.Request.Path.Value, details.Service, details.StatusCode, details.Details);

        var error = Error.Failure(
            code: details.Code ?? "ExternalServiceError",
            description: details.Details ?? "External service error",
            metadata: new Dictionary<string, object>
            {
                ["service"] = details.Service,
                ["origin"] = details.Origin
            });

        return await ExceptionProblemDetailsWriter.WriteAsync(httpContext, exception, [error], details.StatusCode);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "An external service error occurred while processing {RequestPath}: {ExternalService} {ExternalStatusCode} {ErrorDetail}")]
    private static partial void LogExternalServiceError(ILogger logger, Exception exception, string? requestPath, string externalService, int externalStatusCode, string? errorDetail);
}

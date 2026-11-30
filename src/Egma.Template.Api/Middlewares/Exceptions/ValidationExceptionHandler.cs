using Microsoft.AspNetCore.Diagnostics;

namespace Egma.Template.Api.Middlewares.Exceptions;

[ExcludeFromCodeCoverage]
internal sealed partial class ValidationExceptionHandler(ILogger<ValidationExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var errors = exception switch
        {
            FluentValidation.ValidationException validationException => FromFluentValidation(validationException),
            _ => null
        };

        if (errors is null)
        {
            return false;
        }

        if (errors.Count == 0)
        {
            errors.Add(Error.Validation(description: "One or more validation errors have occurred"));
        }

        LogValidationError(logger, exception, httpContext.Request.Path.Value, string.Join(", ", errors.Select(error => $"{error.Code}: {error.Description}")));

        return await ExceptionProblemDetailsWriter.WriteAsync(httpContext, exception, errors);
    }

    private static List<Error> FromFluentValidation(FluentValidation.ValidationException exception) =>
        [.. exception.Errors.Select(error => Error.Validation(error.PropertyName, error.ErrorMessage))];

    [LoggerMessage(Level = LogLevel.Warning, Message = "A validation error occurred while processing {RequestPath}: {ValidationErrors}")]
    private static partial void LogValidationError(ILogger logger, Exception exception, string? requestPath, string validationErrors);
}

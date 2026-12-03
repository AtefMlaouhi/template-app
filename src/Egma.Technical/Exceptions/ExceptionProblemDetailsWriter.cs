namespace Egma.Technical.Exceptions;

using Egma.Technical.Http;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Writes ErrorOr errors produced from exceptions as RFC 7807 problem details,
/// using the same status code mapping as <see cref="EndpointHelper"/>.
/// </summary>
internal static class ExceptionProblemDetailsWriter
{
    internal static async ValueTask<bool> WriteAsync(
        HttpContext httpContext,
        Exception exception,
        IReadOnlyList<Error> errors,
        int? statusCode = null)
    {
        var firstError = errors[0];
        var status = statusCode ?? EndpointHelper.GetStatusCode(firstError.Type);

        var problemDetails = new ProblemDetails
        {
            Status = status,
            Detail = firstError.Description
        };
        problemDetails.Extensions["code"] = firstError.Code;

        if (firstError.Type == ErrorType.Validation)
        {
            problemDetails.Extensions["errors"] = errors
                .GroupBy(error => error.Code)
                .ToDictionary(group => group.Key, group => group.Select(error => error.Description).ToArray());
        }

        if (firstError.Metadata is not null)
        {
            foreach (var (key, value) in firstError.Metadata)
            {
                problemDetails.Extensions[key] = value;
            }
        }

        httpContext.Response.StatusCode = status;

        var problemDetailsService = httpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails,
            Exception = exception
        });
    }
}

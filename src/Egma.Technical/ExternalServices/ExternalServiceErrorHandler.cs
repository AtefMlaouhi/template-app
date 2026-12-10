using System.Net;
using Egma.Technical.Exceptions;

namespace Egma.Technical.ExternalServices;

internal sealed partial class ExternalServiceErrorHandler(
    string serviceName,
    TimeSpan requestTimeout,
    ILogger<ExternalServiceErrorHandler> logger) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(requestTimeout);
        try
        {
            var response = await base.SendAsync(request, timeout.Token);
            if (!response.IsSuccessStatusCode)
                LogFailed(logger, serviceName, (int)response.StatusCode, "HttpStatus");
            return response;
        }
        catch (ExternalServiceException) when (!cancellationToken.IsCancellationRequested)
        {
            return CreateFailureResponse(request, HttpStatusCode.BadGateway, nameof(ExternalServiceException));
        }
        catch (HttpRequestException) when (!cancellationToken.IsCancellationRequested)
        {
            return CreateFailureResponse(request, HttpStatusCode.BadGateway, nameof(HttpRequestException));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return CreateFailureResponse(request, HttpStatusCode.GatewayTimeout, "Timeout");
        }
    }

    private HttpResponseMessage CreateFailureResponse(HttpRequestMessage request, HttpStatusCode statusCode, string failureType)
    {
        LogFailed(logger, serviceName, (int)statusCode, failureType);
        return new HttpResponseMessage(statusCode) { RequestMessage = request };
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "External service {ExternalService} request failed with status {StatusCode}, failure {FailureType}.")]
    private static partial void LogFailed(ILogger logger, string externalService, int statusCode, string failureType);
}

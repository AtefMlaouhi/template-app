using Egma.Template.Application.Abstractions.ExternalServices;
using Microsoft.Extensions.Logging;
using Refit;

namespace Egma.Template.Infrastructure.ExternalServices.GitHub;

internal sealed partial class GitHubService(IGitHubApi api, ILogger<GitHubService> logger) : IGitHubService
{
    public async Task TryGetRepositoryAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var response = await api.GetRepositoryAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
                LogSkipped(logger, (int)response.StatusCode, "HttpStatus");
        }
        catch (ApiRequestException exception) when (!cancellationToken.IsCancellationRequested)
        {
            LogSkipped(logger, null, exception.InnerException is OperationCanceledException ? "Timeout" : nameof(ApiRequestException));
        }
        catch (HttpRequestException) when (!cancellationToken.IsCancellationRequested)
        {
            LogSkipped(logger, null, nameof(HttpRequestException));
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogSkipped(logger, null, "Timeout");
        }
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "GitHub repository observation failed with status {StatusCode}, failure {FailureType}. Item creation will continue.")]
    private static partial void LogSkipped(ILogger logger, int? statusCode, string failureType);
}

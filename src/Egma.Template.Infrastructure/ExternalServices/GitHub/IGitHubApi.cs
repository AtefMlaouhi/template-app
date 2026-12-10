using Egma.Technical.Abstractions.ExternalServices;
using Refit;

namespace Egma.Template.Infrastructure.ExternalServices.GitHub;

public interface IGitHubApi : IExternalService
{
    [Get("/repos/dotnet/runtime")]
    Task<HttpResponseMessage> GetRepositoryAsync(CancellationToken cancellationToken);
}

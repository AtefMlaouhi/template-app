using Egma.Template.Application.Abstractions.ExternalServices;

namespace Egma.Template.Infrastructure.ExternalServices.GitHub;

internal sealed class GitHubService(IGitHubApi api) : IGitHubService
{
    public async Task TryGetRepositoryAsync(CancellationToken cancellationToken)
    {
        using var response = await api.GetRepositoryAsync(cancellationToken);
    }
}

namespace Egma.Template.Application.Abstractions.ExternalServices;

public interface IGitHubService
{
    Task TryGetRepositoryAsync(CancellationToken cancellationToken);
}

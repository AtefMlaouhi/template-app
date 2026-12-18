using Egma.Technical.Abstractions.ExternalServices;
using Refit;

namespace Egma.Template.Infrastructure.ExternalServices.GitHub;

public interface IGitHubApi : IExternalService
{
    [Get("/accounts")]
    Task<HttpResponseMessage> GetAccountsAsync(CancellationToken cancellationToken);
    [Get("/accounts/{id}")]
    Task<HttpResponseMessage> GetAccountAsync(int id, CancellationToken cancellationToken);
    [Get("/parties")]
    Task<HttpResponseMessage> GetPartiesAsync(CancellationToken cancellationToken);
    [Get("/parties/{id}")]
    Task<HttpResponseMessage> GetPartyAsync(int id, CancellationToken cancellationToken);
    [Get("/legalentities")]
    Task<HttpResponseMessage> GetLegalEntitiesAsync(CancellationToken cancellationToken);
    [Get("/legalentities/{id}")]
    Task<HttpResponseMessage> GetLegalEntityAsync(int id, CancellationToken cancellationToken);
}

using System.Net.Http.Json;
using Egma.Template.Application.Abstractions.ExternalServices;

namespace Egma.Template.Infrastructure.ExternalServices.GitHub;

internal sealed class GitHubService(IGitHubApi api) : IGitHubService
{
    public async Task TryGetRepositoryAsync(CancellationToken cancellationToken)
    {
        using var response = await api.GetAccountsAsync(cancellationToken);
        List<Account> account = await response.Content.ReadFromJsonAsync<List<Account>>(cancellationToken);
        using var response1 = await api.GetLegalEntitiesAsync(cancellationToken);
        using var response2 = await api.GetLegalEntityAsync(70, cancellationToken); // Example with ID 1
        using var response3 = await api.GetPartiesAsync(cancellationToken);
        using var response4 = await api.GetPartyAsync(13537598, cancellationToken); // Example with ID 1
    }
}

public class Account
{
    public int AccountId { get; set; }
    public string AccountName { get; set; } = string.Empty;
    public int TopAccountId { get; set; }
    public string TopAccountName { get; set; } = string.Empty;
    public string MarketSegment { get; set; } = string.Empty;
    public bool? GlobalAccount { get; set; }
    public string GlobalClientSegment { get; set; } = string.Empty;
    public decimal? GreenScore { get; set; }
    public string LeadAccountManager { get; set; } = string.Empty;
    public string LeadAccountManagerBP { get; set; } = string.Empty;
    public string Sector { get; set; } = string.Empty;
    public string SubSector { get; set; } = string.Empty;
    public string? SicCode { get; set; }
    public string? Footprint { get; set; }
}

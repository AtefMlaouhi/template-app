using System.Net.Http.Json;
using System.Text.Json;
using Egma.Template.Application.Abstractions.ExternalServices;

namespace Egma.Template.Infrastructure.ExternalServices.GitHub;

internal sealed class GitHubService(IGitHubApi api) : IGitHubService
{
    private const int LegalEntityId = 70;
    private const int PartyId = 13537598;

    public async Task TryGetRepositoryAsync(CancellationToken cancellationToken)
    {
        using var accountsResponse = await api.GetAccountsAsync(cancellationToken);
        if (!accountsResponse.IsSuccessStatusCode)
            return;
        List<Account> accounts = await ReadAccountsAsync(accountsResponse, cancellationToken);

        Func<Task<HttpResponseMessage>>[] remainingCalls =
        [
            () => api.GetLegalEntitiesAsync(cancellationToken),
            () => api.GetLegalEntityAsync(LegalEntityId, cancellationToken),
            () => api.GetPartiesAsync(cancellationToken),
            () => api.GetPartyAsync(PartyId, cancellationToken)
        ];
        foreach (var call in remainingCalls)
        {
            using var response = await call();
            // Failures are already logged by the shared handlers: stop instead of calling an unavailable service again.
            if (!response.IsSuccessStatusCode)
                return;
        }
    }

    private static async Task<List<Account>> ReadAccountsAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<List<Account>>(cancellationToken) ?? [];
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            // An unreadable payload must not block item creation.
            return [];
        }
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

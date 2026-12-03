using Refit;

namespace Egma.Template.Infrastructure.ExternalServices.ItemCatalog;

using Egma.Technical.Abstractions.ExternalServices;

/// <summary>Remote catalog API (configured by <c>ExternalServices:ItemCatalog:BaseUrl</c>).</summary>
public interface IItemCatalogApi
{
    [Get("/catalog/items/suggestions")]
    Task<IReadOnlyList<string>> GetSuggestionsAsync([Query] string prefix, CancellationToken cancellationToken);
}

/// <summary>Real implementation, used when <c>UseFake = false</c>.</summary>
internal sealed class ItemCatalogService(IItemCatalogApi api) : IItemCatalogService
{
    public async Task<ErrorOr<IReadOnlyList<string>>> GetSuggestedNamesAsync(string prefix, CancellationToken cancellationToken)
    {
        try
        {
            return ErrorOrFactory.From(await api.GetSuggestionsAsync(prefix, cancellationToken));
        }
        catch (ApiException exception)
        {
            return Error.Failure("ItemCatalog.Unavailable", $"The item catalog answered {(int)exception.StatusCode}.");
        }
        catch (HttpRequestException)
        {
            return Error.Failure("ItemCatalog.Unavailable", "The item catalog cannot be reached.");
        }
    }
}

/// <summary>Local implementation, used when <c>UseFake = true</c> (Development, Localhost, tests).</summary>
internal sealed class FakeItemCatalogService : IItemCatalogService
{
    private static readonly string[] Names = ["Apple", "Apricot", "Banana", "Blueberry", "Cherry", "Coconut", "Grape", "Lemon", "Mango", "Orange"];

    public Task<ErrorOr<IReadOnlyList<string>>> GetSuggestedNamesAsync(string prefix, CancellationToken cancellationToken)
        => Task.FromResult(ErrorOrFactory.From<IReadOnlyList<string>>(
            [.. Names.Where(name => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))]));
}

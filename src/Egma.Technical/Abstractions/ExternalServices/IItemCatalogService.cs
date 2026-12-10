namespace Egma.Technical.Abstractions.ExternalServices;

public interface IItemCatalogService
{
    Task<ErrorOr<IReadOnlyList<string>>> GetSuggestedNamesAsync(string prefix, CancellationToken cancellationToken);
}

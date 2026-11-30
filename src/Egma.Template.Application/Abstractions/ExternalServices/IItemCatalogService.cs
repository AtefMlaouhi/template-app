namespace Egma.Template.Application.Abstractions.ExternalServices;

/// <summary>
/// Example of an external dependency: a fake implementation is used when <c>UseFake = true</c>, a Refit client otherwise.
/// </summary>
public interface IItemCatalogService
{
    Task<ErrorOr<IReadOnlyList<string>>> GetSuggestedNamesAsync(string prefix, CancellationToken cancellationToken);
}

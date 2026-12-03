namespace Egma.Template.Application.Features.Items.Queries.GetSuggestions;

using Egma.Technical.Abstractions.ExternalServices;
using Egma.Technical.Abstractions.Messaging.Queries;

public sealed record GetItemSuggestionsQuery(string Prefix) : IQuery<IReadOnlyList<string>>;

public sealed class GetItemSuggestionsQueryValidator : AbstractValidator<GetItemSuggestionsQuery>
{
    public GetItemSuggestionsQueryValidator() => RuleFor(query => query.Prefix).NotEmpty().MaximumLength(50);
}

internal sealed class GetItemSuggestionsQueryHandler(IItemCatalogService catalogService)
    : IQueryHandler<GetItemSuggestionsQuery, IReadOnlyList<string>>
{
    public Task<ErrorOr<IReadOnlyList<string>>> Handle(GetItemSuggestionsQuery query, CancellationToken cancellationToken)
        => catalogService.GetSuggestedNamesAsync(query.Prefix, cancellationToken);
}

namespace Egma.Template.Application.Features.Items.Queries.GetAll;

using Egma.Technical.Abstractions.Messaging.Queries;
using Egma.Template.Application.Abstractions.Repositories;
using Models;

public sealed record GetItemsQuery : IQuery<IReadOnlyList<ItemModel>>;

internal sealed class GetItemsQueryHandler(IItemReadRepository itemRepository) : IQueryHandler<GetItemsQuery, IReadOnlyList<ItemModel>>
{
    public async Task<ErrorOr<IReadOnlyList<ItemModel>>> Handle(GetItemsQuery query, CancellationToken cancellationToken)
        => ErrorOrFactory.From(await itemRepository.GetAllAsync(cancellationToken));
}

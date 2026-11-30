namespace Egma.Template.Application.Features.Items.Queries.Get;

using Abstractions.Messaging.Queries;
using Abstractions.Repositories;
using Domain.Items;
using Models;

public sealed record GetItemQuery(Guid ItemId) : IQuery<ItemModel>;

internal sealed class GetItemQueryHandler(IItemRepository itemRepository) : IQueryHandler<GetItemQuery, ItemModel>
{
    public async Task<ErrorOr<ItemModel>> Handle(GetItemQuery query, CancellationToken cancellationToken)
        => await itemRepository.GetAsync(new ItemId(query.ItemId), cancellationToken)
            .Then(ItemModel.From);
}

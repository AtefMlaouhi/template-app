namespace Egma.Template.Application.Features.Items.Queries.Get;

using Egma.Technical.Abstractions.Messaging.Queries;
using Egma.Template.Application.Abstractions.Repositories;
using Domain.Items;
using Models;

public sealed record GetItemQuery(Guid ItemId) : IQuery<ItemModel>;

internal sealed class GetItemQueryHandler(IItemRepository itemRepository) : IQueryHandler<GetItemQuery, ItemModel>
{
    public async Task<ErrorOr<ItemModel>> Handle(GetItemQuery query, CancellationToken cancellationToken)
        => await itemRepository.GetAsync(new ItemId(query.ItemId), cancellationToken)
            .Then(ItemModel.From);
}

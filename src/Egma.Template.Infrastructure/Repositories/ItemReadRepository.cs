using Egma.Template.Application.Abstractions.Repositories;
using Egma.Template.Application.Features.Items.Models;

namespace Egma.Template.Infrastructure.Repositories;

internal sealed class ItemReadRepository(IItemRepository items) : IItemReadRepository
{
    public async Task<IReadOnlyList<ItemModel>> GetAllAsync(CancellationToken cancellationToken)
        => [.. (await items.GetAllAsync(cancellationToken)).Select(ItemModel.From)];
}

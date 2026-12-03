namespace Egma.Template.Application.Abstractions.Repositories;

using Egma.Template.Domain.Items;

public interface IItemRepository
{
    Task AddAsync(Item item, CancellationToken cancellationToken);
    Task<ErrorOr<Item>> GetForUpdateAsync(ItemId id, CancellationToken cancellationToken);
    Task<ErrorOr<Item>> GetAsync(ItemId id, CancellationToken cancellationToken);
    Task<IReadOnlyList<Item>> GetAllAsync(CancellationToken cancellationToken);
    Task<int> PurgeDeletedAsync(DateTime deletedBefore, CancellationToken cancellationToken);
}

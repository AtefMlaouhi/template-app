namespace Egma.Template.Infrastructure.Repositories;

using Egma.Template.Application.Abstractions.Repositories;
using Database;
using Domain.Items;

internal sealed class ItemRepository(AppDbContext dbContext) : IItemRepository
{
    public async Task AddAsync(Item item, CancellationToken cancellationToken)
        => await dbContext.Items.AddAsync(item, cancellationToken);

    public async Task<ErrorOr<Item>> GetForUpdateAsync(ItemId id, CancellationToken cancellationToken)
        => await dbContext.Items.SingleOrDefaultAsync(item => item.Id == id, cancellationToken) is { } item
            ? item
            : ItemErrors.NotFound;

    public async Task<ErrorOr<Item>> GetAsync(ItemId id, CancellationToken cancellationToken)
        => await dbContext.Items.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken) is { } item
            ? item
            : ItemErrors.NotFound;

    public async Task<IReadOnlyList<Item>> GetAllAsync(CancellationToken cancellationToken)
        => await dbContext.Items.AsNoTracking().OrderBy(item => item.Name).ToListAsync(cancellationToken);

    public Task<int> PurgeDeletedAsync(DateTime deletedBefore, CancellationToken cancellationToken)
        => dbContext.Items.IgnoreQueryFilters()
            .Where(item => item.IsDeleted && item.DeletedAt < deletedBefore)
            .ExecuteDeleteAsync(cancellationToken);
}

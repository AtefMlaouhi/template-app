using Egma.Technical.Abstractions.Repositories;
using Egma.Template.Application.Abstractions.Repositories;
using Egma.Template.Application.Features.Items.Models;
using Microsoft.Extensions.Caching.Hybrid;

namespace Egma.Template.Infrastructure.Repositories;

internal sealed class CachedItemReadRepository(
    IItemReadRepository inner,
    HybridCache cache,
    IServiceScopeFactory scopeFactory) : HybridCachedRepository<IItemReadRepository>(inner, cache), IItemReadRepository
{
    internal const string ItemsTag = "template:items";

    public async Task<IReadOnlyList<ItemModel>> GetAllAsync(CancellationToken cancellationToken)
    {
        var items = await GetOrCreateAsync("template:items:all", async token =>
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ItemReadRepository>();
            return (await repository.GetAllAsync(token)).ToArray();
        }, tags: [ItemsTag], cancellationToken: cancellationToken);
        return Array.AsReadOnly(items);
    }
}

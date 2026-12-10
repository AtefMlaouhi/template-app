using Egma.Technical.Abstractions.Repositories;
using Microsoft.Extensions.Caching.Hybrid;

namespace Egma.Template.Infrastructure.Repositories;

internal sealed class ItemCacheInvalidatingUnitOfWork(IUnityOfWork inner, HybridCache cache) : IUnityOfWork
{
    public async Task<ErrorOr<int>> CommitAsync(CancellationToken cancellationToken)
    {
        var result = await inner.CommitAsync(cancellationToken);
        if (!result.IsError)
            await cache.RemoveByTagAsync(CachedItemReadRepository.ItemsTag, CancellationToken.None);
        return result;
    }
}

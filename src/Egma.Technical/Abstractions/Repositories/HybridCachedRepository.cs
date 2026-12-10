using Microsoft.Extensions.Caching.Hybrid;

namespace Egma.Technical.Abstractions.Repositories;

public abstract class HybridCachedRepository<TRepository>(TRepository inner, HybridCache cache)
    where TRepository : class
{
    protected TRepository Inner { get; } = inner ?? throw new ArgumentNullException(nameof(inner));
    protected HybridCache Cache { get; } = cache ?? throw new ArgumentNullException(nameof(cache));

    protected ValueTask<T> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, ValueTask<T>> factory,
        HybridCacheEntryOptions? options = null,
        IEnumerable<string>? tags = null,
        CancellationToken cancellationToken = default)
        => Cache.GetOrCreateAsync(key, factory, options, tags, cancellationToken);
}

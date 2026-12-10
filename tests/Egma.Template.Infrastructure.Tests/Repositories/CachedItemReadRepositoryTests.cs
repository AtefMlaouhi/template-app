using Egma.Technical.Abstractions.Repositories;
using Egma.Technical.Redis;
using Egma.Template.Application.Abstractions.Repositories;
using Egma.Template.Application.Extensions;
using Egma.Template.Domain.Items;
using Egma.Template.Infrastructure.Extensions;
using Egma.Template.Infrastructure.Repositories;
using ErrorOr;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Configuration;

namespace Egma.Template.Infrastructure.Tests.Repositories;

public sealed class CachedItemReadRepositoryTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddInfrastructure_RegistersReadDecoratorOnlyWhenEnabled(bool enabled)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["HybridCache:Items:Enabled"] = enabled.ToString(),
            ["HybridCache:UseRedis"] = "false",
            ["Redis:Enabled"] = "false",
            ["Redis:ConnectionString"] = "localhost:6379",
            ["ConnectionStrings:Default"] = "Server=localhost;Database=egma;",
            ["UseFake"] = "true",
            ["ExternalServices:GitHub:BaseUrl"] = "https://api.github.com",
            ["ExternalServices:GitHub:OAuth2:httpClientName"] = "Egma.Technical.OAuth2"
        });
        builder.AddApplication();
        builder.AddInfrastructure(builder.Configuration);
        await using var provider = builder.Services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IItemReadRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnityOfWork>();

        Assert.Equal(enabled, reader is CachedItemReadRepository);
        Assert.Equal(enabled, unitOfWork is ItemCacheInvalidatingUnitOfWork);
    }

    [Fact]
    public async Task CachedRead_IsReusedAcrossScopesAndInvalidatedAfterCommit()
    {
        var firstItem = Item.Create("Apple", null).Value;
        var secondItem = Item.Create("Banana", null).Value;
        IReadOnlyList<Item> items = [firstItem];
        var repository = Substitute.For<IItemRepository>();
        repository.GetAllAsync(Arg.Any<CancellationToken>()).Returns(_ => Task.FromResult(items));
        var unitOfWork = Substitute.For<IUnityOfWork>();
        unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<ErrorOr<int>>(1));
        await using var provider = CreateProvider(repository, unitOfWork);

        await using (var scope = provider.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<IItemReadRepository>().GetAllAsync(default);
            Assert.Equal("Apple", Assert.Single(result).Name);
            Assert.Equal(firstItem.Id.Value, result[0].Id);
            Assert.Throws<NotSupportedException>(() => ((IList<Egma.Template.Application.Features.Items.Models.ItemModel>)result)[0] =
                result[0] with { Name = "Changed" });
        }

        items = [secondItem];
        await using (var scope = provider.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<IItemReadRepository>().GetAllAsync(default);
            Assert.Equal("Apple", Assert.Single(result).Name);
            Assert.False((await scope.ServiceProvider.GetRequiredService<IUnityOfWork>().CommitAsync(default)).IsError);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<IItemReadRepository>().GetAllAsync(default);
            Assert.Equal("Banana", Assert.Single(result).Name);
        }
        await repository.Received(2).GetAllAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FailedCommit_DoesNotInvalidateCache()
    {
        var repository = Substitute.For<IItemRepository>();
        repository.GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Item>>([Item.Create("Apple", null).Value]));
        var unitOfWork = Substitute.For<IUnityOfWork>();
        unitOfWork.CommitAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ErrorOr<int>>(Error.Failure("Database.CommitFailed", "Commit failed.")));
        await using var provider = CreateProvider(repository, unitOfWork);
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IItemReadRepository>();
        await reader.GetAllAsync(default);

        var result = await scope.ServiceProvider.GetRequiredService<IUnityOfWork>().CommitAsync(default);
        await reader.GetAllAsync(default);

        Assert.True(result.IsError);
        Assert.Equal("Database.CommitFailed", result.FirstError.Code);
        await repository.Received(1).GetAllAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FailedInvalidation_IsReportedAfterSuccessfulCommit()
    {
        var unitOfWork = Substitute.For<IUnityOfWork>();
        unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult<ErrorOr<int>>(1));
        var cache = Substitute.For<HybridCache>();
        cache.RemoveByTagAsync(CachedItemReadRepository.ItemsTag, CancellationToken.None)
            .Returns(_ => ValueTask.FromException(new InvalidOperationException("Cache unavailable.")));
        var decorator = new ItemCacheInvalidatingUnitOfWork(unitOfWork, cache);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => decorator.CommitAsync(default));

        Assert.Equal("Cache unavailable.", error.Message);
        await unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FailedRead_IsNotCached()
    {
        var repository = Substitute.For<IItemRepository>();
        var attempts = 0;
        repository.GetAllAsync(Arg.Any<CancellationToken>()).Returns(_ =>
            ++attempts == 1
                ? Task.FromException<IReadOnlyList<Item>>(new InvalidOperationException("Read failed."))
                : Task.FromResult<IReadOnlyList<Item>>([Item.Create("Apple", null).Value]));
        await using var provider = CreateProvider(repository, Substitute.For<IUnityOfWork>());
        await using var scope = provider.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IItemReadRepository>();

        await Assert.ThrowsAsync<InvalidOperationException>(() => reader.GetAllAsync(default));
        Assert.Equal("Apple", Assert.Single(await reader.GetAllAsync(default)).Name);
        Assert.Equal(2, attempts);
    }

    [Fact]
    public async Task CachedRead_SerializesModelsForSharedDistributedCache()
    {
        await using var sharedProvider = new ServiceCollection().AddDistributedMemoryCache().BuildServiceProvider();
        var sharedCache = new SharedCache(sharedProvider.GetRequiredService<IDistributedCache>());
        var repository = Substitute.For<IItemRepository>();
        repository.GetAllAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Item>>([Item.Create("Apple", "Fresh").Value]));
        var unitOfWork = Substitute.For<IUnityOfWork>();
        await using var first = CreateProvider(repository, unitOfWork, sharedCache);
        await using var second = CreateProvider(repository, unitOfWork, sharedCache);
        await using var firstScope = first.CreateAsyncScope();
        await using var secondScope = second.CreateAsyncScope();

        var expected = await firstScope.ServiceProvider.GetRequiredService<IItemReadRepository>().GetAllAsync(default);
        var actual = await secondScope.ServiceProvider.GetRequiredService<IItemReadRepository>().GetAllAsync(default);

        Assert.Equal(expected, actual);
        Assert.Equal("Fresh", Assert.Single(actual).Description);
        await repository.Received(1).GetAllAsync(Arg.Any<CancellationToken>());
    }

    private static ServiceProvider CreateProvider(
        IItemRepository repository, IUnityOfWork unitOfWork, IDistributedCache? distributedCache = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        if (distributedCache is not null)
            services.AddSingleton(distributedCache);
        services.AddTechnicalHybridCache(new ConfigurationBuilder().Build());
        services.AddSingleton(repository);
        services.AddScoped<ItemReadRepository>();
        services.AddScoped<IItemReadRepository>(provider => provider.GetRequiredService<ItemReadRepository>());
        services.Decorate<IItemReadRepository, CachedItemReadRepository>();
        services.AddSingleton(unitOfWork);
        services.Decorate<IUnityOfWork, ItemCacheInvalidatingUnitOfWork>();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    private sealed class SharedCache(IDistributedCache inner) : IDistributedCache
    {
        public byte[]? Get(string key) => inner.Get(key);
        public Task<byte[]?> GetAsync(string key, CancellationToken token = default) => inner.GetAsync(key, token);
        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => inner.Set(key, value, options);
        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
            => inner.SetAsync(key, value, options, token);
        public void Refresh(string key) => inner.Refresh(key);
        public Task RefreshAsync(string key, CancellationToken token = default) => inner.RefreshAsync(key, token);
        public void Remove(string key) => inner.Remove(key);
        public Task RemoveAsync(string key, CancellationToken token = default) => inner.RemoveAsync(key, token);
    }
}

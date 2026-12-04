using Egma.Technical.Domain.Core;
using Egma.Technical.Domain.Core.Interfaces;
using Egma.Technical.Database.Interceptors;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Egma.Template.Infrastructure.Tests.Database.Interceptors;

public class PersistenceSaveChangesInterceptorTests
{
    [Fact]
    public async Task SavingChangesAsync_UpdatesAuditFieldsAndPublishesDomainEvents()
    {
        var utcNow = new DateTimeOffset(2026, 12, 3, 16, 0, 0, TimeSpan.Zero);
        var publisher = Substitute.For<IPublisher>();
        var interceptor = CreateInterceptor(publisher, utcNow);
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(interceptor)
            .Options;
        var aggregate = new TestAggregate(Guid.NewGuid());
        aggregate.AddDomainEvent(new TestDomainEvent(Guid.NewGuid()));

        await using var context = new TestDbContext(options);
        context.Aggregates.Add(aggregate);
        await context.SaveChangesAsync();

        Assert.Equal(utcNow.UtcDateTime, aggregate.CreatedAt);
        Assert.Empty(aggregate.DomainEvents);
        await publisher.Received(1).Publish(Arg.Any<INotification>(), CancellationToken.None);
    }

    [Fact]
    public void SavingChanges_RejectsSynchronousSaveWithPendingDomainEvents()
    {
        var utcNow = new DateTimeOffset(2026, 12, 3, 16, 0, 0, TimeSpan.Zero);
        var interceptor = CreateInterceptor(Substitute.For<IPublisher>(), utcNow);
        var options = new DbContextOptionsBuilder<TestDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(interceptor)
            .Options;
        var aggregate = new TestAggregate(Guid.NewGuid());
        aggregate.AddDomainEvent(new TestDomainEvent(Guid.NewGuid()));

        using var context = new TestDbContext(options);
        context.Aggregates.Add(aggregate);

        var exception = Assert.Throws<InvalidOperationException>(() => context.SaveChanges());

        Assert.Contains("Use SaveChangesAsync instead.", exception.Message);
        Assert.Equal(utcNow.UtcDateTime, aggregate.CreatedAt);
    }

    private static PersistenceSaveChangesInterceptor CreateInterceptor(IPublisher publisher, DateTimeOffset utcNow)
        => new(new HttpContextAccessor(), new FixedTimeProvider(utcNow), publisher);

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class TestDbContext(DbContextOptions<TestDbContext> options) : DbContext(options)
    {
        public DbSet<TestAggregate> Aggregates => Set<TestAggregate>();
    }

    private sealed class TestAggregate(Guid id) : Entity<Guid>(id)
    {
        public void AddDomainEvent(IDomainEvent domainEvent) => RaiseDomainEvent(domainEvent);
    }

    private sealed record TestDomainEvent(Guid Id) : IDomainEvent;
}

using System.Text.Json;
using Egma.Template.Contract.IntegrationEvents;
using Egma.Template.Infrastructure.Database;
using Egma.Technical.Configurations;
using Egma.Technical.Messaging;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Egma.Template.Infrastructure.Tests.Messaging;

public class OutboxReplayServiceTests
{
    [Fact]
    public async Task ReplayAsync_UsesTimeProviderForLastReplayedAtUtc()
    {
        var options = new DbContextOptionsBuilder<MassTransitDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var appOptions = Options.Create(new AppOptions { AppSchema = "app", MassTransitSchema = "massTransit" });
        var expectedUtcNow = new DateTimeOffset(2026, 12, 3, 16, 0, 0, TimeSpan.Zero);
        var timeProvider = new FixedTimeProvider(expectedUtcNow);
        var publishEndpoint = Substitute.For<IPublishEndpoint>();
        var registry = Substitute.For<IOutboxReplayMessageRegistry>();
        var eventType = typeof(ItemCreatedIntegrationEvent);
        var archive = new OutboxMessageArchive
        {
            ArchiveId = 42,
            ContentType = "application/json",
            MessageType = eventType.Name,
            Body = JsonSerializer.Serialize(new ItemCreatedIntegrationEvent(Guid.NewGuid(), "Test item"))
        };
        registry.Resolve(archive.MessageType)
            .Returns(new OutboxReplayMessageRegistration(eventType, OutboxReplayMode.Publish));

        await using (var dbContext = new MassTransitDbContext(options, appOptions))
        {
            dbContext.OutboxMessageArchives.Add(archive);
            await dbContext.SaveChangesAsync();

            var service = new OutboxReplayService(
                new MassTransitOutboxArchiveStore(dbContext),
                publishEndpoint,
                Substitute.For<ISendEndpointProvider>(),
                registry,
                timeProvider);

            await service.ReplayAsync(archive.ArchiveId, CancellationToken.None);
        }

        await using var verificationContext = new MassTransitDbContext(options, appOptions);
        var replayedArchive = await verificationContext.OutboxMessageArchives
            .AsNoTracking()
            .SingleAsync(message => message.ArchiveId == archive.ArchiveId);

        Assert.Equal(expectedUtcNow.UtcDateTime, replayedArchive.LastReplayedAtUtc);
        Assert.Equal(1, replayedArchive.ReplayCount);
        await publishEndpoint.Received(1).Publish(Arg.Any<object>(), eventType, CancellationToken.None);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}

using System.Text.Json;
using Egma.Technical.Messaging;
using MassTransit;

namespace Egma.Technical.Tests.Messaging;

public class OutboxReplayServiceTests
{
    private readonly IOutboxArchiveStore archiveStore = Substitute.For<IOutboxArchiveStore>();
    private readonly IPublishEndpoint publishEndpoint = Substitute.For<IPublishEndpoint>();
    private readonly ISendEndpointProvider sendEndpointProvider = Substitute.For<ISendEndpointProvider>();
    private readonly ISendEndpoint sendEndpoint = Substitute.For<ISendEndpoint>();
    private readonly IOutboxReplayMessageRegistry registry = Substitute.For<IOutboxReplayMessageRegistry>();
    private readonly DateTimeOffset replayTime = new(2026, 12, 4, 12, 0, 0, TimeSpan.FromHours(2));
    private readonly OutboxMessageArchive archive = CreateArchive();

    public OutboxReplayServiceTests()
    {
        archiveStore.FindAsync(archive.ArchiveId, Arg.Any<CancellationToken>()).Returns(archive);
        registry.Resolve(archive.MessageType)
            .Returns(new OutboxReplayMessageRegistration(typeof(Message), OutboxReplayMode.Publish));
        sendEndpointProvider.GetSendEndpoint(Arg.Any<Uri>()).Returns(sendEndpoint);
    }

    [Theory]
    [InlineData(OutboxReplayMode.Publish, false, false)]
    [InlineData(OutboxReplayMode.Publish, true, true)]
    [InlineData(OutboxReplayMode.Send, false, true)]
    [InlineData(OutboxReplayMode.Send, true, false)]
    public async Task ReplayAsync_DispatchesPayloadAndOnlyUpdatesReplayMetadata(
        OutboxReplayMode mode, bool enveloped, bool lowerCase)
    {
        using var cancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        var message = new Message(archive.MessageId, "Archived message");
        var payload = JsonSerializer.Serialize(message, new JsonSerializerOptions
        {
            PropertyNamingPolicy = lowerCase ? JsonNamingPolicy.CamelCase : null
        });
        archive.Body = enveloped ? """{"message":""" + payload + ""","headers":{"source":"archive"}}""" : payload;
        registry.Resolve(archive.MessageType).Returns(new OutboxReplayMessageRegistration(typeof(Message), mode));
        var expectedArchive = JsonSerializer.Deserialize<OutboxMessageArchive>(JsonSerializer.Serialize(archive))!;
        expectedArchive.ReplayCount++;
        expectedArchive.LastReplayedAtUtc = replayTime.UtcDateTime;
        var service = CreateService();

        await service.ReplayAsync(archive.ArchiveId, token);

        await archiveStore.Received(1).FindAsync(archive.ArchiveId, token);
        registry.Received(1).Resolve(archive.MessageType);
        if (mode == OutboxReplayMode.Publish)
        {
            await publishEndpoint.Received(1).Publish(
                Arg.Is<object>(value => value.Equals(message)), typeof(Message), token);
            Assert.Empty(sendEndpointProvider.ReceivedCalls());
            Assert.Empty(sendEndpoint.ReceivedCalls());
        }
        else
        {
            await sendEndpointProvider.Received(1).GetSendEndpoint(new Uri(archive.DestinationAddress!));
            await sendEndpoint.Received(1).Send(
                Arg.Is<object>(value => value.Equals(message)), typeof(Message), token);
            Assert.Empty(publishEndpoint.ReceivedCalls());
        }
        await archiveStore.Received(1).SaveChangesAsync(token);
        Assert.Equivalent(expectedArchive, archive, strict: true);
        Assert.Equal(DateTimeKind.Utc, archive.LastReplayedAtUtc!.Value.Kind);
    }

    [Fact]
    public async Task ReplayAsync_PublishesWithoutDestinationAddress()
    {
        archive.DestinationAddress = null;

        await CreateService().ReplayAsync(archive.ArchiveId, CancellationToken.None);

        await publishEndpoint.Received(1).Publish(Arg.Any<object>(), typeof(Message), CancellationToken.None);
        Assert.Empty(sendEndpointProvider.ReceivedCalls());
        await archiveStore.Received(1).SaveChangesAsync(CancellationToken.None);
    }

    [Fact]
    public async Task ReplayAsync_ThrowsWhenArchiveDoesNotExist()
    {
        archiveStore.FindAsync(archive.ArchiveId, Arg.Any<CancellationToken>())
            .Returns((OutboxMessageArchive?)null);

        var exception = await Assert.ThrowsAsync<KeyNotFoundException>(
            () => CreateService().ReplayAsync(archive.ArchiveId, CancellationToken.None));

        Assert.Contains(archive.ArchiveId.ToString(), exception.Message);
        Assert.Empty(registry.ReceivedCalls());
        await AssertNoDispatchOrSave();
    }

    [Fact]
    public async Task ReplayAsync_ThrowsWhenMessageTypeIsNotRegistered()
    {
        registry.Resolve(archive.MessageType).Returns((OutboxReplayMessageRegistration?)null);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateService().ReplayAsync(archive.ArchiveId, CancellationToken.None));

        Assert.Contains(archive.MessageType, exception.Message);
        await AssertNoDispatchOrSave();
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("123")]
    [InlineData("\"not an object\"")]
    [InlineData("{\"message\":[]}")]
    [InlineData("{\"Id\":\"not-a-guid\"}")]
    public async Task ReplayAsync_RejectsMalformedOrIncompatiblePayload(string body)
    {
        archive.Body = body;

        await Assert.ThrowsAnyAsync<JsonException>(
            () => CreateService().ReplayAsync(archive.ArchiveId, CancellationToken.None));

        await AssertNoDispatchOrSave();
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{\"message\":null}")]
    public async Task ReplayAsync_RejectsNullMessage(string body)
    {
        archive.Body = body;

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateService().ReplayAsync(archive.ArchiveId, CancellationToken.None));

        Assert.Equal("Unable to deserialize the archived message.", exception.Message);
        await AssertNoDispatchOrSave();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t")]
    public async Task ReplayAsync_RequiresDestinationForSend(string? destination)
    {
        archive.DestinationAddress = destination;
        registry.Resolve(archive.MessageType)
            .Returns(new OutboxReplayMessageRegistration(typeof(Message), OutboxReplayMode.Send));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateService().ReplayAsync(archive.ArchiveId, CancellationToken.None));

        Assert.Equal("A destination address is required for send replay.", exception.Message);
        await AssertNoDispatchOrSave();
    }

    [Fact]
    public async Task ReplayAsync_RejectsInvalidDestinationUri()
    {
        archive.DestinationAddress = "not an absolute uri";
        registry.Resolve(archive.MessageType)
            .Returns(new OutboxReplayMessageRegistration(typeof(Message), OutboxReplayMode.Send));

        await Assert.ThrowsAsync<UriFormatException>(
            () => CreateService().ReplayAsync(archive.ArchiveId, CancellationToken.None));

        await AssertNoDispatchOrSave();
    }

    [Theory]
    [InlineData(FailureStage.Find)]
    [InlineData(FailureStage.Resolve)]
    [InlineData(FailureStage.Publish)]
    [InlineData(FailureStage.GetSendEndpoint)]
    [InlineData(FailureStage.Send)]
    [InlineData(FailureStage.Save)]
    public async Task ReplayAsync_PropagatesDependencyFailure(FailureStage stage)
    {
        var exception = new InvalidOperationException("Dependency failed");
        ConfigureFailure(stage, exception);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(
            () => CreateService().ReplayAsync(archive.ArchiveId, CancellationToken.None));

        Assert.Same(exception, actual);
        await AssertMetadataAfterFailure(stage);
    }

    [Theory]
    [InlineData(FailureStage.Find)]
    [InlineData(FailureStage.Publish)]
    [InlineData(FailureStage.Send)]
    [InlineData(FailureStage.Save)]
    public async Task ReplayAsync_PropagatesCancellation(FailureStage stage)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var exception = new OperationCanceledException(cancellation.Token);
        ConfigureFailure(stage, exception);

        var actual = await Assert.ThrowsAsync<OperationCanceledException>(
            () => CreateService().ReplayAsync(archive.ArchiveId, cancellation.Token));

        Assert.Same(exception, actual);
        Assert.Equal(cancellation.Token, actual.CancellationToken);
        await archiveStore.Received(1).FindAsync(archive.ArchiveId, cancellation.Token);
        await AssertMetadataAfterFailure(stage);
    }

    [Theory]
    [InlineData(OutboxReplayMode.Publish)]
    [InlineData(OutboxReplayMode.Send)]
    public async Task ReplayAsync_WaitsForDispatchBeforeUpdatingOrSaving(OutboxReplayMode mode)
    {
        var dispatch = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        registry.Resolve(archive.MessageType).Returns(new OutboxReplayMessageRegistration(typeof(Message), mode));
        publishEndpoint.Publish(Arg.Any<object>(), typeof(Message), Arg.Any<CancellationToken>()).Returns(dispatch.Task);
        sendEndpoint.Send(Arg.Any<object>(), typeof(Message), Arg.Any<CancellationToken>()).Returns(dispatch.Task);

        var replay = CreateService().ReplayAsync(archive.ArchiveId, CancellationToken.None);
        Assert.False(replay.IsCompleted);
        Assert.Equal(2, archive.ReplayCount);
        await archiveStore.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());

        dispatch.SetResult();
        await replay.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(3, archive.ReplayCount);
        Assert.Equal(replayTime.UtcDateTime, archive.LastReplayedAtUtc);
        await archiveStore.Received(1).SaveChangesAsync(CancellationToken.None);
    }

    [Fact]
    public async Task ReplayAsync_WaitsForMetadataToBeSaved()
    {
        var save = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        archiveStore.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(save.Task);

        var replay = CreateService().ReplayAsync(archive.ArchiveId, CancellationToken.None);

        Assert.False(replay.IsCompleted);
        Assert.Equal(3, archive.ReplayCount);
        Assert.Equal(replayTime.UtcDateTime, archive.LastReplayedAtUtc);
        await archiveStore.Received(1).SaveChangesAsync(CancellationToken.None);
        save.SetResult();
        await replay.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private OutboxReplayService CreateService() =>
        new(archiveStore, publishEndpoint, sendEndpointProvider, registry, new FixedTimeProvider(replayTime));

    private async Task AssertNoDispatchOrSave()
    {
        Assert.Empty(publishEndpoint.ReceivedCalls());
        Assert.Empty(sendEndpointProvider.ReceivedCalls());
        Assert.Empty(sendEndpoint.ReceivedCalls());
        await archiveStore.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        Assert.Equal(2, archive.ReplayCount);
        Assert.Equal(archive.ArchivedAtUtc, archive.LastReplayedAtUtc);
    }

    private async Task AssertMetadataAfterFailure(FailureStage stage)
    {
        if (stage == FailureStage.Save)
        {
            Assert.Equal(3, archive.ReplayCount);
            Assert.Equal(replayTime.UtcDateTime, archive.LastReplayedAtUtc);
            await archiveStore.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        }
        else
        {
            Assert.Equal(2, archive.ReplayCount);
            Assert.Equal(archive.ArchivedAtUtc, archive.LastReplayedAtUtc);
            await archiveStore.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        }
    }

    private void ConfigureFailure(FailureStage stage, Exception exception)
    {
        if (stage is FailureStage.GetSendEndpoint or FailureStage.Send)
            registry.Resolve(archive.MessageType)
                .Returns(new OutboxReplayMessageRegistration(typeof(Message), OutboxReplayMode.Send));

        switch (stage)
        {
            case FailureStage.Find:
                archiveStore.FindAsync(archive.ArchiveId, Arg.Any<CancellationToken>())
                    .Returns(Task.FromException<OutboxMessageArchive?>(exception));
                break;
            case FailureStage.Resolve:
                registry.Resolve(archive.MessageType).Returns(_ => throw exception);
                break;
            case FailureStage.Publish:
                publishEndpoint.Publish(Arg.Any<object>(), typeof(Message), Arg.Any<CancellationToken>())
                    .Returns(Task.FromException(exception));
                break;
            case FailureStage.GetSendEndpoint:
                sendEndpointProvider.GetSendEndpoint(Arg.Any<Uri>()).Returns(Task.FromException<ISendEndpoint>(exception));
                break;
            case FailureStage.Send:
                sendEndpoint.Send(Arg.Any<object>(), typeof(Message), Arg.Any<CancellationToken>())
                    .Returns(Task.FromException(exception));
                break;
            case FailureStage.Save:
                archiveStore.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException(exception));
                break;
        }
    }

    private static OutboxMessageArchive CreateArchive()
    {
        var archivedAt = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
        var messageId = Guid.NewGuid();
        return new OutboxMessageArchive
        {
            ArchiveId = 42,
            SequenceNumber = 123,
            EnqueueTime = archivedAt.AddMinutes(-2),
            SentTime = archivedAt.AddMinutes(-1),
            Headers = """{"header":"value"}""",
            Properties = """{"property":"value"}""",
            InboxMessageId = Guid.NewGuid(),
            InboxConsumerId = Guid.NewGuid(),
            OutboxId = Guid.NewGuid(),
            MessageId = messageId,
            ContentType = "application/json",
            MessageType = typeof(Message).FullName!,
            Body = JsonSerializer.Serialize(new Message(messageId, "Archived message")),
            ConversationId = Guid.NewGuid(),
            CorrelationId = Guid.NewGuid(),
            InitiatorId = Guid.NewGuid(),
            RequestId = Guid.NewGuid(),
            SourceAddress = "loopback://localhost/source",
            DestinationAddress = "loopback://localhost/destination",
            ResponseAddress = "loopback://localhost/response",
            FaultAddress = "loopback://localhost/fault",
            ExpirationTime = archivedAt.AddDays(1),
            ArchivedAtUtc = archivedAt,
            ReplayCount = 2,
            LastReplayedAtUtc = archivedAt
        };
    }

    public enum FailureStage { Find, Resolve, Publish, GetSendEndpoint, Send, Save }

    public sealed record Message(Guid Id, string Name);

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}

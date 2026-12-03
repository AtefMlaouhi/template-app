namespace Egma.Template.Infrastructure.Messaging;

using System.Text.Json;
using Egma.Template.Infrastructure.Database;
using Contract.IntegrationEvents;
using MassTransit;

public enum OutboxReplayMode
{
    Publish,
    Send
}

public sealed record OutboxReplayMessageRegistration(Type MessageType, OutboxReplayMode Mode);

public interface IOutboxReplayMessageRegistry
{
    OutboxReplayMessageRegistration? Resolve(string messageType);
}

public sealed class OutboxReplayMessageRegistry : IOutboxReplayMessageRegistry
{
    private static readonly IReadOnlyList<OutboxReplayMessageRegistration> Registrations =
    [
        new(typeof(ItemCreatedIntegrationEvent), OutboxReplayMode.Publish),
        new(typeof(ItemUpdatedIntegrationEvent), OutboxReplayMode.Publish),
        new(typeof(ItemDeletedIntegrationEvent), OutboxReplayMode.Publish)
    ];

    public OutboxReplayMessageRegistration? Resolve(string messageType)
        => Registrations.FirstOrDefault(registration =>
            messageType.Contains(registration.MessageType.Name, StringComparison.Ordinal));
}

public sealed class OutboxReplayService(
    MassTransitDbContext dbContext,
    IPublishEndpoint publishEndpoint,
    ISendEndpointProvider sendEndpointProvider,
    IOutboxReplayMessageRegistry registry,
    TimeProvider timeProvider)
{
    public async Task ReplayAsync(long archiveId, CancellationToken cancellationToken)
    {
        var archive = await dbContext.OutboxMessageArchives
            .FirstOrDefaultAsync(message => message.ArchiveId == archiveId, cancellationToken) ?? throw new KeyNotFoundException($"Outbox archive {archiveId} was not found.");
        var registration = registry.Resolve(archive.MessageType) ?? throw new InvalidOperationException($"Replay is not registered for message type '{archive.MessageType}'.");
        var message = JsonSerializer.Deserialize(
            ExtractMessagePayload(archive.Body),
            registration.MessageType,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new InvalidOperationException("Unable to deserialize the archived message.");
        if (registration.Mode == OutboxReplayMode.Publish)
        {
            await publishEndpoint.Publish(message, registration.MessageType, cancellationToken);
        }
        else
        {
            if (string.IsNullOrWhiteSpace(archive.DestinationAddress))
                throw new InvalidOperationException("A destination address is required for send replay.");

            var endpoint = await sendEndpointProvider.GetSendEndpoint(new Uri(archive.DestinationAddress));
            await endpoint.Send(message, registration.MessageType, cancellationToken);
        }

        archive.ReplayCount++;
        archive.LastReplayedAtUtc = timeProvider.GetUtcNow().UtcDateTime;

        await dbContext.CommitAsync(cancellationToken).Switch(
            _ => { },
            _ => throw new InvalidOperationException("Unable to persist the replay and its outbox message."));
    }

    private static string ExtractMessagePayload(string body)
    {
        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;
        return root.ValueKind == JsonValueKind.Object && root.TryGetProperty("message", out var message)
            ? message.GetRawText()
            : root.GetRawText();
    }
}
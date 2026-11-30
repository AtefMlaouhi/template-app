namespace Egma.Template.Infrastructure.Messaging;

public sealed class OutboxMessageArchive
{
    public long ArchiveId { get; set; }
    public long SequenceNumber { get; set; }
    public DateTime? EnqueueTime { get; set; }
    public DateTime SentTime { get; set; }
    public string? Headers { get; set; }
    public string? Properties { get; set; }
    public Guid? InboxMessageId { get; set; }
    public Guid? InboxConsumerId { get; set; }
    public Guid? OutboxId { get; set; }
    public Guid MessageId { get; set; }
    public string ContentType { get; set; } = string.Empty;
    public string MessageType { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public Guid? ConversationId { get; set; }
    public Guid? CorrelationId { get; set; }
    public Guid? InitiatorId { get; set; }
    public Guid? RequestId { get; set; }
    public string? SourceAddress { get; set; }
    public string? DestinationAddress { get; set; }
    public string? ResponseAddress { get; set; }
    public string? FaultAddress { get; set; }
    public DateTime? ExpirationTime { get; set; }
    public DateTime ArchivedAtUtc { get; set; }
    public int ReplayCount { get; set; }
    public DateTime? LastReplayedAtUtc { get; set; }
}
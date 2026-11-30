namespace Egma.Template.Infrastructure.Database.Configurations.MassTransits;

using Egma.Template.Infrastructure.Messaging;

[ExcludeFromCodeCoverage]
[MassTransitDbConfiguration]
public sealed class OutboxMessageArchiveConfiguration : IEntityTypeConfiguration<OutboxMessageArchive>
{
    public void Configure(EntityTypeBuilder<OutboxMessageArchive> builder)
    {
        builder.ToTable("OutboxMessageArchive");
        builder.HasKey(message => message.ArchiveId);
        builder.Property(message => message.ContentType).HasMaxLength(256).IsRequired();
        builder.Property(message => message.MessageType).IsRequired();
        builder.Property(message => message.Body).IsRequired();
        builder.Property(message => message.SourceAddress).HasMaxLength(256);
        builder.Property(message => message.DestinationAddress).HasMaxLength(256);
        builder.Property(message => message.ResponseAddress).HasMaxLength(256);
        builder.Property(message => message.FaultAddress).HasMaxLength(256);
        builder.HasIndex(message => message.SequenceNumber).IsUnique();
        builder.HasIndex(message => message.MessageId);
        builder.HasIndex(message => message.CorrelationId);
        builder.HasIndex(message => message.ArchivedAtUtc);
    }
}
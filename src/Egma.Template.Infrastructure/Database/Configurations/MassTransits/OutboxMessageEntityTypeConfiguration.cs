namespace Egma.Template.Infrastructure.Database.Configurations.MassTransits;

using MassTransit.EntityFrameworkCoreIntegration;

[ExcludeFromCodeCoverage]
[MassTransitDbConfiguration]
public sealed class OutboxMessageEntityTypeConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
        => builder.ToTable(
            OutboxMessageArchiveTrigger.SourceTableName,
            tableBuilder => tableBuilder.HasTrigger(OutboxMessageArchiveTrigger.Name));
}

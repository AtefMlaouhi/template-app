namespace Egma.Template.Infrastructure.Database.Configurations.MassTransits;

using MassTransit.EntityFrameworkCoreIntegration;

[ExcludeFromCodeCoverage]
[MassTransitDbConfiguration]
public sealed class OutboxStateEntityTypeConfiguration : IEntityTypeConfiguration<OutboxState>
{
    public void Configure(EntityTypeBuilder<OutboxState> builder)
        => builder.ToTable("OutboxState");
}
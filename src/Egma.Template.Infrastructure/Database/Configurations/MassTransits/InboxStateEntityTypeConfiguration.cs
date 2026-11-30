namespace Egma.Template.Infrastructure.Database.Configurations.MassTransits;

using MassTransit.EntityFrameworkCoreIntegration;

[ExcludeFromCodeCoverage]
[MassTransitDbConfiguration]
public sealed class InboxStateEntityTypeConfiguration : IEntityTypeConfiguration<InboxState>
{
    public void Configure(EntityTypeBuilder<InboxState> builder)
        => builder.ToTable("InboxState");
}
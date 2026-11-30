namespace Egma.Template.Infrastructure.Database.Configurations.App;

using Domain.Tenants;

[ExcludeFromCodeCoverage]
public class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.ToTable("Tenant");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Id).HasConversion(
            tenantId => tenantId.Value,
            value => TenantId.Create(value));

        builder.Property(t => t.ExternalTenantId).HasMaxLength(100).IsRequired();
        builder.Property(t => t.Name).HasMaxLength(200).IsRequired();
        builder.Property(t => t.IsActive).IsRequired();

        builder.HasIndex(t => t.ExternalTenantId).IsUnique();
    }
}

namespace Egma.Template.Infrastructure.Database.Configurations.App;

using Domain.Items;

[ExcludeFromCodeCoverage]
public sealed class ItemConfiguration : IEntityTypeConfiguration<Item>
{
    public void Configure(EntityTypeBuilder<Item> builder)
    {
        builder.ToTable("Item");
        builder.HasKey(item => item.Id);
        builder.Property(item => item.Id)
            .HasConversion(id => id.Value, value => new ItemId(value))
            .ValueGeneratedNever();
        builder.Property(item => item.Name).HasMaxLength(ItemErrors.NameMaxLength).IsRequired();
        builder.Property(item => item.Description).HasMaxLength(ItemErrors.DescriptionMaxLength);
        builder.Property(item => item.Version).IsRequired().IsConcurrencyToken();
        builder.Property(item => item.CreatedBy).HasMaxLength(200);
        builder.Property(item => item.UpdatedBy).HasMaxLength(200);
        builder.Property(item => item.DeletedBy).HasMaxLength(200);
        builder.HasQueryFilter(item => !item.IsDeleted);
        builder.HasIndex(item => item.Name);
        builder.HasIndex(item => item.IsDeleted).HasFilter("[IsDeleted] = 1");
    }
}

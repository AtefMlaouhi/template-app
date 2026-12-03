namespace Egma.Template.Domain.Items;

using Technical.Domain.Core;
using Technical.Domain.Core.Interfaces;
using Events;

/// <summary>Example aggregate: replace it with your own domain.</summary>
public sealed class Item : Entity<ItemId>, IAggregateRoot, IDeletable
{
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public int Version { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; set; }
    public string? DeletedBy { get; set; }

    private Item() : base(ItemId.New()) { }

    private Item(ItemId id, string name, string? description) : base(id)
    {
        Name = name;
        Description = description;
        Version = 1;
    }

    public static ErrorOr<Item> Create(string? name, string? description)
        => Validate(name, description)
            .Then(_ => new Item(ItemId.New(), name!.Trim(), Normalize(description)))
            .ThenDo(item => item.RaiseDomainEvent(new ItemCreated(item.Id, item.Name)));

    public ErrorOr<Success> Update(string? name, string? description)
        => EnsureNotDeleted()
            .Then(_ => Validate(name, description))
            .ThenDo(_ =>
            {
                Name = name!.Trim();
                Description = Normalize(description);
                Version++;
                RaiseDomainEvent(new ItemUpdated(Id, Name));
            });

    public ErrorOr<Success> Delete()
        => EnsureNotDeleted()
            .ThenDo(_ =>
            {
                IsDeleted = true;
                Version++;
                RaiseDomainEvent(new ItemDeleted(Id));
            });

    private ErrorOr<Success> EnsureNotDeleted() => IsDeleted ? ItemErrors.AlreadyDeleted : Result.Success;

    private static ErrorOr<Success> Validate(string? name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            return ItemErrors.NameRequired;
        if (name.Trim().Length > ItemErrors.NameMaxLength)
            return ItemErrors.NameTooLong;
        if (description?.Length > ItemErrors.DescriptionMaxLength)
            return ItemErrors.DescriptionTooLong;
        return Result.Success;
    }

    private static string? Normalize(string? description) => string.IsNullOrWhiteSpace(description) ? null : description.Trim();
}

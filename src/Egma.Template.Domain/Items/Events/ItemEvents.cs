namespace Egma.Template.Domain.Items.Events;

using Egma.Technical.Domain.Core;

public sealed class ItemCreated(ItemId itemId, string name) : DomainEvent
{
    public ItemId ItemId { get; } = itemId;
    public string Name { get; } = name;
}

public sealed class ItemUpdated(ItemId itemId, string name) : DomainEvent
{
    public ItemId ItemId { get; } = itemId;
    public string Name { get; } = name;
}

public sealed class ItemDeleted(ItemId itemId) : DomainEvent
{
    public ItemId ItemId { get; } = itemId;
}

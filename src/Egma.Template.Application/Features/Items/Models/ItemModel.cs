namespace Egma.Template.Application.Features.Items.Models;

using Domain.Items;

public sealed record ItemModel(
    Guid Id,
    string Name,
    string? Description,
    int Version,
    DateTime CreatedAt,
    string? CreatedBy,
    DateTime? UpdatedOn,
    string? UpdatedBy)
{
    internal static ItemModel From(Item item)
        => new(item.Id.Value, item.Name, item.Description, item.Version, item.CreatedAt, item.CreatedBy, item.UpdatedOn, item.UpdatedBy);
}

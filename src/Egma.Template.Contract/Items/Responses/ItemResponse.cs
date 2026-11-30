namespace Egma.Template.Contract.Items.Responses;

public sealed record ItemResponse(
    Guid Id,
    string Name,
    string? Description,
    int Version,
    DateTime CreatedAt,
    string? CreatedBy,
    DateTime? UpdatedOn,
    string? UpdatedBy);

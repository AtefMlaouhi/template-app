namespace Egma.Template.Contract.Items.Requests;

public sealed record CreateItemRequest(string Name, string? Description);

public sealed record UpdateItemRequest(string Name, string? Description);

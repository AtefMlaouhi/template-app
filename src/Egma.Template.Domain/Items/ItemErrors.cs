namespace Egma.Template.Domain.Items;

public static class ItemErrors
{
    public const int NameMaxLength = 200;
    public const int DescriptionMaxLength = 1000;

    public static readonly Error NotFound = Error.NotFound("Item.NotFound", "The item was not found.");
    public static readonly Error NameRequired = Error.Validation("Item.NameRequired", "The item name is required.");
    public static readonly Error NameTooLong = Error.Validation("Item.NameTooLong", $"The item name cannot exceed {NameMaxLength} characters.");
    public static readonly Error DescriptionTooLong = Error.Validation("Item.DescriptionTooLong", $"The item description cannot exceed {DescriptionMaxLength} characters.");
    public static readonly Error AlreadyDeleted = Error.Conflict("Item.AlreadyDeleted", "The item is already deleted.");
}

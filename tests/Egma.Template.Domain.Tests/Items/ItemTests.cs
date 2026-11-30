namespace Egma.Template.Domain.Tests.Items;

using Domain.Items;
using Domain.Items.Events;

public sealed class ItemTests
{
    [Fact]
    public void Create_TrimsValues_AndRaisesItemCreated()
    {
        var item = Item.Create("  Apple ", "  ").Value;

        item.Name.Should().Be("Apple");
        item.Description.Should().BeNull();
        item.Version.Should().Be(1);
        item.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ItemCreated>()
            .Which.ItemId.Should().Be(item.Id);
    }

    [Theory]
    [InlineData(null, "Item.NameRequired")]
    [InlineData(" ", "Item.NameRequired")]
    public void Create_WithInvalidName_ReturnsValidationError(string? name, string code)
        => Item.Create(name, null).FirstError.Code.Should().Be(code);

    [Fact]
    public void Create_WithTooLongName_ReturnsValidationError()
        => Item.Create(new string('a', ItemErrors.NameMaxLength + 1), null).FirstError.Should().Be(ItemErrors.NameTooLong);

    [Fact]
    public void Update_ChangesValues_IncrementsVersion_AndRaisesItemUpdated()
    {
        var item = Item.Create("Apple", null).Value;
        item.ClearDomainEvents();

        item.Update("Banana", "Yellow").IsError.Should().BeFalse();

        item.Name.Should().Be("Banana");
        item.Description.Should().Be("Yellow");
        item.Version.Should().Be(2);
        item.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<ItemUpdated>();
    }

    [Fact]
    public void Update_WithInvalidName_KeepsTheItemUnchanged()
    {
        var item = Item.Create("Apple", null).Value;
        item.ClearDomainEvents();

        item.Update("", null).FirstError.Should().Be(ItemErrors.NameRequired);

        item.Name.Should().Be("Apple");
        item.Version.Should().Be(1);
        item.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Delete_MarksAsDeleted_AndCannotBeDoneTwice()
    {
        var item = Item.Create("Apple", null).Value;

        item.Delete().IsError.Should().BeFalse();
        item.IsDeleted.Should().BeTrue();
        item.DomainEvents.OfType<ItemDeleted>().Should().ContainSingle();

        item.Delete().FirstError.Should().Be(ItemErrors.AlreadyDeleted);
        item.Update("Banana", null).FirstError.Should().Be(ItemErrors.AlreadyDeleted);
    }
}

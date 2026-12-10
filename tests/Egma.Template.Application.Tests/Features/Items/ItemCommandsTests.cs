using Egma.Technical.Abstractions.Messaging.Publisher;
using Egma.Technical.Abstractions.Repositories;
using Egma.Template.Application.Abstractions.Repositories;
using Egma.Template.Application.Abstractions.ExternalServices;
using Egma.Template.Application.Features.IntegrationEvents;
using Egma.Template.Application.Features.Items.Commands.Create;
using Egma.Template.Application.Features.Items.Commands.Update;
using Egma.Template.Application.Tests.Helpers;
using Egma.Template.Contract.IntegrationEvents;
using Egma.Template.Domain.Items;
using Egma.Template.Domain.Items.Events;

namespace Egma.Template.Application.Tests.Features.Items;

public sealed class ItemCommandsTests
{
    private readonly IItemRepository _repository = Substitute.For<IItemRepository>();
    private readonly IUnityOfWork _unitOfWork = Substitute.For<IUnityOfWork>();
    private readonly IGitHubService _gitHubService = Substitute.For<IGitHubService>();

    [Fact]
    public async Task Create_AddsTheItem_Commits_AndReturnsTheCommittedAuditFields()
    {
        var createdAt = new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc);
        Item? added = null;
        _repository.When(repository => repository.AddAsync(Arg.Any<Item>(), Arg.Any<CancellationToken>()))
            .Do(call => added = call.Arg<Item>());
        _unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            added!.CreatedAt = createdAt;
            return ErrorOrFactory.From(1);
        });

        var result = await TransactionalCommandHandler.Create(_unitOfWork, postCommit => new CreateItemCommandHandler(_repository, postCommit, _gitHubService))
            .Handle(new CreateItemCommand("Apple", null), CancellationToken.None);

        result.Value.Name.Should().Be("Apple");
        result.Value.CreatedAt.Should().Be(createdAt);
        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_OfAMissingItem_ReturnsNotFound_WithoutCommitting()
    {
        _repository.GetForUpdateAsync(Arg.Any<ItemId>(), Arg.Any<CancellationToken>()).Returns((ErrorOr<Item>)ItemErrors.NotFound);

        var result = await TransactionalCommandHandler.Create(_unitOfWork, postCommit => new UpdateItemCommandHandler(_repository, postCommit))
            .Handle(new UpdateItemCommand(Guid.NewGuid(), "Banana", null), CancellationToken.None);

        result.FirstError.Should().Be(ItemErrors.NotFound);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void CreateValidator_RejectsEmptyAndTooLongNames()
    {
        var validator = new CreateItemCommandValidator();

        validator.Validate(new CreateItemCommand("", null)).IsValid.Should().BeFalse();
        validator.Validate(new CreateItemCommand(new string('a', ItemErrors.NameMaxLength + 1), null)).IsValid.Should().BeFalse();
        validator.Validate(new CreateItemCommand("Apple", null)).IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task ItemCreated_IsTranslatedIntoAnIntegrationEventWithPrimitiveValues()
    {
        var publisher = Substitute.For<IIntegrationEventPublisher>();
        var item = Item.Create("Apple", null).Value;

        await new PublishIntegrationEventsOnDomainEvents(publisher).Handle(new ItemCreated(item.Id, item.Name), CancellationToken.None);

        await publisher.Received(1).PublishAsync(
            Arg.Is<ItemCreatedIntegrationEvent>(message => message.ItemId == item.Id.Value && message.Name == "Apple"),
            Arg.Any<CancellationToken>());
    }
}

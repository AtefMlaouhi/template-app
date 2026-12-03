namespace Egma.Template.Application.Features.Items.Commands.Update;

using Egma.Technical.Abstractions.Messaging.Commands;
using Egma.Template.Application.Abstractions.Repositories;
using Domain.Items;
using Models;

public sealed record UpdateItemCommand(Guid ItemId, string Name, string? Description) : CommandBase<ItemModel>;

public sealed class UpdateItemCommandValidator : AbstractValidator<UpdateItemCommand>
{
    public UpdateItemCommandValidator()
    {
        RuleFor(command => command.ItemId).NotEmpty();
        RuleFor(command => command.Name).NotEmpty().MaximumLength(ItemErrors.NameMaxLength);
        RuleFor(command => command.Description).MaximumLength(ItemErrors.DescriptionMaxLength);
    }
}

internal sealed class UpdateItemCommandHandler(IItemRepository itemRepository, IPostCommitResponse postCommitResponse)
    : ICommandHandler<UpdateItemCommand, ItemModel>
{
    public async Task<ErrorOr<ItemModel>> Handle(UpdateItemCommand command, CancellationToken cancellationToken)
        => await itemRepository.GetForUpdateAsync(new ItemId(command.ItemId), cancellationToken)
            .Then(item => item.Update(command.Name, command.Description)
                .Then(_ => postCommitResponse.Build(() => ItemModel.From(item))));
}

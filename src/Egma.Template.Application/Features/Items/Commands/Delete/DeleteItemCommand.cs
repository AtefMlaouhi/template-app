namespace Egma.Template.Application.Features.Items.Commands.Delete;

using Egma.Technical.Abstractions.Messaging.Commands;
using Egma.Template.Application.Abstractions.Repositories;
using Domain.Items;

public sealed record DeleteItemCommand(Guid ItemId) : CommandBase<Deleted>;

public sealed class DeleteItemCommandValidator : AbstractValidator<DeleteItemCommand>
{
    public DeleteItemCommandValidator() => RuleFor(command => command.ItemId).NotEmpty();
}

internal sealed class DeleteItemCommandHandler(IItemRepository itemRepository) : ICommandHandler<DeleteItemCommand, Deleted>
{
    public async Task<ErrorOr<Deleted>> Handle(DeleteItemCommand command, CancellationToken cancellationToken)
        => await itemRepository.GetForUpdateAsync(new ItemId(command.ItemId), cancellationToken)
            .Then(item => item.Delete())
            .Then(_ => Result.Deleted);
}

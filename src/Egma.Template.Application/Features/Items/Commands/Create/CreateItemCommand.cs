namespace Egma.Template.Application.Features.Items.Commands.Create;

using Egma.Technical.Abstractions.Messaging.Commands;
using Egma.Template.Application.Abstractions.Repositories;
using Egma.Template.Application.Abstractions.ExternalServices;
using Domain.Items;
using Models;

public sealed record CreateItemCommand(string Name, string? Description) : CommandBase<ItemModel>;

public sealed class CreateItemCommandValidator : AbstractValidator<CreateItemCommand>
{
    public CreateItemCommandValidator()
    {
        RuleFor(command => command.Name).NotEmpty().MaximumLength(ItemErrors.NameMaxLength);
        RuleFor(command => command.Description).MaximumLength(ItemErrors.DescriptionMaxLength);
    }
}

internal sealed class CreateItemCommandHandler(
    IItemRepository itemRepository,
    IPostCommitResponse postCommitResponse,
    IGitHubService gitHubService)
    : ICommandHandler<CreateItemCommand, ItemModel>
{
    public async Task<ErrorOr<ItemModel>> Handle(CreateItemCommand command, CancellationToken cancellationToken)
    {
        await gitHubService.TryGetRepositoryAsync(cancellationToken);
        return await Item.Create(command.Name, command.Description)
            .ThenDoAsync(item => itemRepository.AddAsync(item, cancellationToken))
            // Audit fields are set on save: the response is rebuilt once the command is committed.
            .Then(item => postCommitResponse.Build(() => ItemModel.From(item)));
    }
}

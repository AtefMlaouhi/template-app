using Egma.Template.Application.Abstractions.Behaviors;
using Egma.Template.Application.Abstractions.Messaging.Commands;
using Egma.Template.Application.Abstractions.Repositories;

namespace Egma.Template.Application.Tests.Helpers;

/// <summary>Runs a command handler through <see cref="TransactionBehavior{TRequest,TResponse}"/>, as the MediatR pipeline does.</summary>
internal sealed class TransactionalCommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>
{
    private readonly CommandExecutionContext context = new();
    private readonly IUnityOfWork unitOfWork;
    private readonly ICommandHandler<TCommand, TResponse> handler;

    public TransactionalCommandHandler(IUnityOfWork unitOfWork, Func<IPostCommitResponse, ICommandHandler<TCommand, TResponse>> createHandler)
    {
        this.unitOfWork = unitOfWork;
        handler = createHandler(context);
    }

    public Task<ErrorOr<TResponse>> Handle(TCommand command, CancellationToken cancellationToken)
        => new TransactionBehavior<TCommand, ErrorOr<TResponse>>(unitOfWork, context)
            .Handle(command, token => handler.Handle(command, token), cancellationToken);
}

internal static class TransactionalCommandHandler
{
    public static TransactionalCommandHandler<TCommand, TResponse> Create<TCommand, TResponse>(
        IUnityOfWork unitOfWork, Func<IPostCommitResponse, ICommandHandler<TCommand, TResponse>> createHandler)
        where TCommand : ICommand<TResponse>
        => new(unitOfWork, createHandler);
}

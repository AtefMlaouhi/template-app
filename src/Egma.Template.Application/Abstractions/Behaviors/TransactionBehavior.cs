namespace Egma.Template.Application.Abstractions.Behaviors;

using Messaging.Commands;
using Repositories;

/// <summary>
/// Commits the unit of work once a command handler succeeds; handlers never commit themselves.
/// Queries, failed commands and commands sent while another command is running are not committed here.
/// </summary>
internal sealed class TransactionBehavior<TRequest, TResponse>(
    IUnityOfWork unitOfWork,
    CommandExecutionContext commandContext) : IPipelineBehavior<TRequest, TResponse>
    where TRequest : IRequest<TResponse>
    where TResponse : IErrorOr
{
    private static readonly bool IsCommand = typeof(TRequest).GetInterfaces()
        .Any(type => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ICommand<>));

    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (!IsCommand || commandContext.Depth > 0)
        {
            return await next(cancellationToken);
        }

        commandContext.Depth++;
        try
        {
            commandContext.Reset();
            var response = await next(cancellationToken);
            return await response.ThenAsync(async () => (await unitOfWork.CommitAsync(cancellationToken)).Match(
                _ => commandContext.BuildPostCommitResponse() switch
                {
                    null => response,
                    TResponse postCommitResponse => postCommitResponse,
                    var other => throw new InvalidOperationException(
                        $"{typeof(TRequest).Name} built a post-commit response of type '{other.GetType()}' instead of '{typeof(TResponse)}'.")
                },
                ErrorOrResponse<TResponse>.FromErrors));
        }
        finally
        {
            commandContext.Reset();
            commandContext.Depth--;
        }
    }
}

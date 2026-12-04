namespace Egma.Technical.Abstractions.Messaging.Commands;

public sealed class CommandExecutionContext : IPostCommitResponse
{
    private Func<IErrorOr>? postCommitFactory;

    internal int Depth { get; set; }

    public TResponse Build<TResponse>(Func<TResponse> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        postCommitFactory = () => (ErrorOr<TResponse>)factory();
        return factory();
    }

    internal IErrorOr? BuildPostCommitResponse()
    {
        var factory = postCommitFactory;
        postCommitFactory = null;
        return factory?.Invoke();
    }

    internal void Reset() => postCommitFactory = null;
}

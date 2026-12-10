namespace Egma.Technical.Abstractions.Messaging.Commands;

public interface IPostCommitResponse
{
    TResponse Build<TResponse>(Func<TResponse> factory);
}

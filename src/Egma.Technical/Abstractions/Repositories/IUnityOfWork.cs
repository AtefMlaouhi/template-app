namespace Egma.Technical.Abstractions.Repositories;

public interface IUnityOfWork
{
    Task<ErrorOr<int>> CommitAsync(CancellationToken cancellationToken);
}

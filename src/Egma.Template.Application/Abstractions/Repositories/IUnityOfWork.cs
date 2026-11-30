namespace Egma.Template.Application.Abstractions.Repositories;

public interface IUnityOfWork
{
    Task<ErrorOr<int>> CommitAsync(CancellationToken cancellationToken);
}

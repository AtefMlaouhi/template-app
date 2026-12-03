namespace Egma.Technical.Abstractions.Messaging.Commands;

public interface ICommand<TResponse> : IRequest<ErrorOr<TResponse>>;

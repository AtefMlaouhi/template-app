namespace Egma.Technical.Abstractions.Messaging.Queries;

public interface IQuery<TResponse> : IRequest<ErrorOr<TResponse>>;
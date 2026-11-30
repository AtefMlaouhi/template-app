namespace Egma.Template.Application.Abstractions.Messaging.Queries;

public interface IQuery<TResponse> : IRequest<ErrorOr<TResponse>>;
namespace Egma.Template.Application.Abstractions.Messaging.Commands;

public interface ICommand<TResponse> : IRequest<ErrorOr<TResponse>>;

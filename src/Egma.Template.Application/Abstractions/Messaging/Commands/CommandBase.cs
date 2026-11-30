namespace Egma.Template.Application.Abstractions.Messaging.Commands;

public abstract record CommandBase<TResult> : ICommand<TResult>;

namespace Egma.Technical.Abstractions.Messaging.Commands;

public abstract record CommandBase<TResult> : ICommand<TResult>;

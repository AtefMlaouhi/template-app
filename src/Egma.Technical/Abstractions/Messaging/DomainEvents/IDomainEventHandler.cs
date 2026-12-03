namespace Egma.Technical.Abstractions.Messaging.DomainEvents;

using Egma.Technical.Domain.Core.Interfaces;

/// <summary>
/// Handles a domain event directly; the MediatR plumbing (<see cref="DomainEventNotification{TDomainEvent}"/>) is bridged here.
/// </summary>
/// <remarks>
/// Domain event handlers run inside <c>SaveChangesAsync</c>, in the database transaction and <b>before</b> the commit.
/// Anything they do must therefore be rolled back with it:
/// <list type="bullet">
/// <item>allowed: changes to tracked entities through repositories, and integration events through
/// <see cref="Publisher.IIntegrationEventPublisher"/> (written to the outbox, sent only once committed);</item>
/// <item>forbidden: external side effects (HTTP calls, files, e-mails, direct bus publishing) and
/// <c>IUnityOfWork.CommitAsync</c>. Anything leaving the process goes through an integration event,
/// consumed after the commit.</item>
/// </list>
/// This rule is enforced by <c>DomainEventHandlers_ShouldNotHaveExternalSideEffects</c> (architecture tests).
/// <para>
/// Handlers of the same event run one after the other, ordered by <see cref="DomainEventHandlerOrderAttribute"/>
/// (0 by default) then by type full name; the integration event translation always runs last. Prefer independent
/// handlers; when one relies on another, state it with <see cref="DomainEventHandlerOrderAttribute"/>.
/// </para>
/// </remarks>
public interface IDomainEventHandler<TDomainEvent> : INotificationHandler<DomainEventNotification<TDomainEvent>>
    where TDomainEvent : IDomainEvent
{
    Task Handle(TDomainEvent domainEvent, CancellationToken cancellationToken);

    Task INotificationHandler<DomainEventNotification<TDomainEvent>>.Handle(
        DomainEventNotification<TDomainEvent> notification, CancellationToken cancellationToken)
        => Handle(notification.DomainEvent, cancellationToken);
}

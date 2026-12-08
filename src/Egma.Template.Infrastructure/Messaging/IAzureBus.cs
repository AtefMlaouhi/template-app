using MassTransit;

namespace Egma.Template.Infrastructure.Messaging;

/// <summary>
/// Marker interface for the Azure Service Bus bus. Used with MassTransit MultiBus pattern.
/// </summary>
public interface IAzureBus : IBus;

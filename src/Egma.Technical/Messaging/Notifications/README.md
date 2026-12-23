# MassTransit Notifications with Destination (Internal/External)

## 🎯 Overview

This system implements intelligent routing of MassTransit notifications based on their destination:

- **Internal**: Passes through RabbitMQ (internal microservices communication)
- **External**: Passes through Azure Service Bus (external integration)
- **Both**: Sent on both transports

`NotificationPublisher` writes every notification to the outbox, so all of them
are archived. External notifications are wrapped in an `ExternalBusMessage`
envelope and relayed to the external bus by the application; that delivery is at
least once, so external consumers must be idempotent.

## 📁 Structure

Each class/interface/enum has **its own file** (1 file = 1 type):

```
Notifications/
├── NotificationDestination.cs          # Enum for destination
├── INotification.cs                    # Base interface
├── INotificationPublisher.cs           # Service interface
├── NotificationPublisher.cs            # Implementation
├── INotificationConsumerConfigurator.cs # Configurator interface
├── NotificationConsumerConfigurator.cs  # Configurator implementation
├── NotificationConsumerBase.cs         # Abstract base consumer class
├── NotificationDestinationFilter.cs    # Destination validation filter
└── NotificationServiceCollectionExtensions.cs # Extensions
```

## 🚀 Usage

### 1. Define a notification

```csharp
namespace MyApp.Notifications;

public class UserCreatedNotification : INotification
{
    public Guid CorrelationId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public NotificationDestination Destination { get; set; }

    public int UserId { get; set; }
    public string Email { get; set; }
}
```

### 2. Register services

```csharp
// Startup.cs
services.AddMassTransit(x =>
{
    // RabbitMQ configuration (internal)
    x.UsingRabbitMq((context, cfg) => { /* ... */ });
  
    // Azure Service Bus configuration (external)
    x.AddServiceBusMessageScheduler();
});

services.AddNotificationPublishing();
```

### 3. Publish a notification

```csharp
public class UserService
{
    private readonly INotificationPublisher _publisher;

    public UserService(INotificationPublisher publisher)
    {
        _publisher = publisher;
    }

    public async Task CreateUserAsync(CreateUserRequest request, CancellationToken ct)
    {
        // Create user
        var user = new User { Email = request.Email };
        await _context.Users.AddAsync(user, ct);
        await _context.SaveChangesAsync(ct);

        // Publish notification
        var notification = new UserCreatedNotification
        {
            UserId = user.Id,
            Email = user.Email,
            CorrelationId = Guid.NewGuid(),
            CreatedAtUtc = DateTime.UtcNow,
            Destination = NotificationDestination.Internal  // 🔴 RabbitMQ only
        };

        await _publisher.PublishAsync(notification, ct);
    }
}
```

### 4. Consume a notification

```csharp
public class UserCreatedNotificationConsumer : NotificationConsumerBase<UserCreatedNotification>
{
    public UserCreatedNotificationConsumer(ILogger<UserCreatedNotificationConsumer> logger)
        : base(logger)
    {
    }

    protected override async Task HandleNotificationAsync(
        UserCreatedNotification notification,
        CancellationToken cancellationToken)
    {
        Logger.LogInformation("Processing user created event for {Email}", notification.Email);
        // Process notification
        await Task.CompletedTask;
    }
}
```

## 🎯 Destinations

### Internal (RabbitMQ)

```csharp
notification.Destination = NotificationDestination.Internal;
```

✅ Used for internal microservices communication
✅ Faster, lower latency
✅ Ideal for internal workflows

### External (Azure Service Bus)

```csharp
notification.Destination = NotificationDestination.External;
```

✅ Used for external integrations
✅ Can reach third-party systems
✅ Better external traceability

### Both (RabbitMQ + Azure Service Bus)

```csharp
notification.Destination = NotificationDestination.Both;
```

✅ Published on both transports
✅ Useful for critical notifications
✅ Guarantees delivery even if one transport is down

## 🔥 Fire and Forget

For notifications where you don't need to wait for publication:

```csharp
await _publisher.PublishFireAndForgetAsync(notification, ct);
// Immediate return, publishing in background
```

## 📊 Logs

Notifications generate structured logs:

```
📨 Notification received - CorrelationId: {guid}, Destination: Internal
✅ Notification processed - CorrelationId: {guid}
❌ Error processing notification - CorrelationId: {guid}
```

## ⚠️ Golden Rules

- ✅ **1 file = 1 type** (class, interface, enum)
- ✅ Always implement `INotification`
- ✅ Use `NotificationConsumerBase<T>` for consumers
- ✅ Always specify `Destination`
- ✅ Logs via LoggerMessage (CA1848 compliant)
- ✅ **All comments and docs in English**

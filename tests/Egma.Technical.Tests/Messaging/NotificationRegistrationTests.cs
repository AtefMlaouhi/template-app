using Egma.Technical.Messaging.Notifications;
using MassTransit;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Egma.Technical.Tests.Messaging;

public class NotificationRegistrationTests
{
    [Fact]
    public void NotificationConsumerConfigurator_RejectsNullDependencies()
    {
        var configurator = Substitute.For<IBusRegistrationConfigurator>();
        var logger = Substitute.For<ILogger<NotificationConsumerConfigurator>>();

        Assert.Throws<ArgumentNullException>(() => new NotificationConsumerConfigurator(null!, logger));
        Assert.Throws<ArgumentNullException>(() => new NotificationConsumerConfigurator(configurator, null!));
    }

    [Fact]
    public void RegisterConsumer_RegistersConsumerAndLogsIt()
    {
        var busConfigurator = Substitute.For<IBusRegistrationConfigurator>();
        var logger = Substitute.For<ILogger<NotificationConsumerConfigurator>>();
        logger.IsEnabled(LogLevel.Information).Returns(true);
        var configurator = new NotificationConsumerConfigurator(busConfigurator, logger);

        configurator.RegisterConsumer<TestConsumer, TestNotification>("internal", "external");

        Assert.Contains(
            busConfigurator.ReceivedCalls(),
            call => call.GetMethodInfo().Name.Contains("AddConsumer", StringComparison.Ordinal));
        var log = Assert.Single(logger.ReceivedCalls(), call => call.GetMethodInfo().Name == nameof(ILogger.Log));
        Assert.Equal(LogLevel.Information, log.GetArguments()[0]);
    }

    [Fact]
    public void AddNotificationPublishing_RegistersScopedConfigurator()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Substitute.For<IBusRegistrationConfigurator>());
        services.AddLogging();
        var returned = services.AddNotificationPublishing();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.Same(services, returned);
        Assert.IsType<NotificationConsumerConfigurator>(
            scope.ServiceProvider.GetRequiredService<INotificationConsumerConfigurator>());
        using var anotherScope = provider.CreateScope();
        Assert.NotSame(
            scope.ServiceProvider.GetRequiredService<INotificationConsumerConfigurator>(),
            anotherScope.ServiceProvider.GetRequiredService<INotificationConsumerConfigurator>());
    }

    [Fact]
    public void ConfigureNotificationMethods_ReturnConfiguratorAndRejectNull()
    {
        var configurator = Substitute.For<IBusRegistrationConfigurator>();

        Assert.Same(configurator, configurator.ConfigureInternalNotifications());
        Assert.Same(configurator, configurator.ConfigureExternalNotifications());
        Assert.Throws<ArgumentNullException>(
            () => NotificationServiceCollectionExtensions.ConfigureInternalNotifications(null!));
        Assert.Throws<ArgumentNullException>(
            () => NotificationServiceCollectionExtensions.ConfigureExternalNotifications(null!));
    }

    public sealed class TestNotification : INotification
    {
        public NotificationDestination Destination { get; set; }
        public Guid CorrelationId { get; } = Guid.NewGuid();
        public DateTime CreatedAtUtc { get; } = DateTime.UtcNow;
    }

    public sealed class TestConsumer : IConsumer<TestNotification>
    {
        public Task Consume(ConsumeContext<TestNotification> context) => Task.CompletedTask;
    }
}

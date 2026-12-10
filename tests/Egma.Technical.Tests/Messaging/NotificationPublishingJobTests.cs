using Egma.Technical.Messaging.Jobs;
using Egma.Technical.Messaging.Notifications;
using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using NSubstitute.Core;

namespace Egma.Technical.Tests.Messaging;

public class NotificationPublishingJobTests
{
    [Fact]
    public async Task ExecuteAsync_PublishesThreeInternalNotifications()
    {
        using var cancellation = new CancellationTokenSource();
        var publisher = new RecordingPublisher();
        var logger = CreateLogger();
        var job = new NotificationPublishingJob(publisher, logger);

        await job.ExecuteAsync(cancellation.Token);

        Assert.Equal(3, publisher.Notifications.Count);
        Assert.All(publisher.Notifications, notification =>
        {
            Assert.Equal(NotificationDestination.Internal, notification.Notification.Destination);
            Assert.NotEqual(Guid.Empty, notification.Notification.CorrelationId);
            Assert.NotEqual(default, notification.Notification.CreatedAtUtc);
            Assert.Equal(cancellation.Token, notification.CancellationToken);
        });
        Assert.Equal(5, GetLogCalls(logger).Count);
        Assert.All(GetLogCalls(logger), call => Assert.Equal(LogLevel.Information, call.GetArguments()[0]));
    }

    [Fact]
    public async Task ExecuteAsync_LogsAndRethrowsPublishFailure()
    {
        var failure = new InvalidOperationException("Publish failed");
        var publisher = new RecordingPublisher((_, _) => Task.FromException(failure));
        var logger = CreateLogger();

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new NotificationPublishingJob(publisher, logger).ExecuteAsync());

        Assert.Same(failure, actual);
        Assert.Single(publisher.Notifications);
        var logCalls = GetLogCalls(logger);
        Assert.Equal(3, logCalls.Count);
        Assert.Equal(LogLevel.Error, logCalls[^1].GetArguments()[0]);
        Assert.Same(failure, logCalls[^1].GetArguments()[3]);
    }

    [Fact]
    public void Constructor_RejectsNullDependencies()
    {
        var publisher = Substitute.For<INotificationPublisher>();
        var logger = Substitute.For<ILogger<NotificationPublishingJob>>();

        Assert.Throws<ArgumentNullException>(() => new NotificationPublishingJob(null!, logger));
        Assert.Throws<ArgumentNullException>(() => new NotificationPublishingJob(publisher, null!));
    }

    [Fact]
    public void AddNotificationPublishingJob_RegistersScopedJobAndRejectsNull()
    {
        var services = new ServiceCollection();
        services.AddSingleton(Substitute.For<INotificationPublisher>());
        services.AddLogging();
        var configuration = new ConfigurationBuilder().Build();

        Assert.Same(services, services.AddNotificationPublishingJob(configuration));
        using var provider = services.BuildServiceProvider();
        Assert.IsType<NotificationPublishingJob>(provider.CreateScope().ServiceProvider.GetRequiredService<NotificationPublishingJob>());

        Assert.Throws<ArgumentNullException>(
            () => NotificationPublishingJobExtensions.AddNotificationPublishingJob(null!, configuration));
        Assert.Throws<ArgumentNullException>(
            () => services.AddNotificationPublishingJob(null!));
    }

    [Fact]
    public void ScheduleNotificationPublishingJob_RemovesJobWhenDisabled()
    {
        var recurringJobs = Substitute.For<IRecurringJobManager>();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Messaging:EnableNotificationPublishing"] = "false" })
            .Build();

        recurringJobs.ScheduleNotificationPublishingJob(configuration);

        recurringJobs.Received(1).RemoveIfExists("notification-publishing-job");
        Assert.DoesNotContain(
            recurringJobs.ReceivedCalls(),
            call => call.GetMethodInfo().Name.Contains("AddOrUpdate", StringComparison.Ordinal));
    }

    [Fact]
    public void ScheduleNotificationPublishingJob_SchedulesJobWhenEnabled()
    {
        var recurringJobs = Substitute.For<IRecurringJobManager>();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Messaging:EnableNotificationPublishing"] = "true",
                ["Hangfire:RecurringJobs:NotificationPublishing:Cron"] = "0 */4 * * *"
            })
            .Build();

        recurringJobs.ScheduleNotificationPublishingJob(configuration);

        var call = Assert.Single(
            recurringJobs.ReceivedCalls(),
            received => received.GetMethodInfo().Name.Contains("AddOrUpdate", StringComparison.Ordinal));
        var arguments = call.GetArguments();
        Assert.Equal("notification-publishing-job", arguments[0]);
        Assert.Equal("0 */4 * * *", arguments[2]);
        Assert.Equal(TimeZoneInfo.Utc, Assert.IsType<RecurringJobOptions>(arguments[3]).TimeZone);
        Assert.DoesNotContain(
            recurringJobs.ReceivedCalls(),
            received => received.GetMethodInfo().Name.Contains("RemoveIfExists", StringComparison.Ordinal));
    }

    [Fact]
    public void ScheduleNotificationPublishingJob_RejectsNullDependencies()
    {
        var recurringJobs = Substitute.For<IRecurringJobManager>();
        var configuration = new ConfigurationBuilder().Build();

        Assert.Throws<ArgumentNullException>(
            () => NotificationPublishingJobExtensions.ScheduleNotificationPublishingJob(null!, configuration));
        Assert.Throws<ArgumentNullException>(
            () => recurringJobs.ScheduleNotificationPublishingJob(null!));
    }

    private static ILogger<NotificationPublishingJob> CreateLogger()
    {
        var logger = Substitute.For<ILogger<NotificationPublishingJob>>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        return logger;
    }

    private static List<ICall> GetLogCalls(ILogger<NotificationPublishingJob> logger) =>
        logger.ReceivedCalls().Where(call => call.GetMethodInfo().Name == nameof(ILogger.Log)).ToList();

    private sealed class RecordingPublisher(
        Func<INotification, CancellationToken, Task>? publish = null) : INotificationPublisher
    {
        public List<(INotification Notification, CancellationToken CancellationToken)> Notifications { get; } = [];

        public Task PublishAsync<TNotification>(TNotification notification, CancellationToken cancellationToken)
            where TNotification : class, INotification
        {
            Notifications.Add((notification, cancellationToken));
            return publish?.Invoke(notification, cancellationToken) ?? Task.CompletedTask;
        }

        public Task PublishFireAndForgetAsync<TNotification>(
            TNotification notification,
            CancellationToken cancellationToken)
            where TNotification : class, INotification =>
            PublishAsync(notification, cancellationToken);
    }
}

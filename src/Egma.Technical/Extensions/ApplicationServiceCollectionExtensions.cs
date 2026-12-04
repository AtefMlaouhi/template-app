using System.Reflection;
using Egma.Technical.Abstractions.Behaviors;
using Egma.Technical.Abstractions.Messaging.Commands;
using Egma.Technical.Abstractions.Messaging.Publisher;
using Microsoft.Extensions.DependencyInjection;

namespace Egma.Technical.Extensions;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddValidatedOptions<TOptions>(this IServiceCollection services, string sectionName)
        where TOptions : class
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrEmpty(sectionName);

        services
            .AddOptions<TOptions>()
            .BindConfiguration(sectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        return services;
    }

    public static IServiceCollection AddCommandTransactions(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddScoped<CommandExecutionContext>();
        services.AddScoped<IPostCommitResponse>(provider => provider.GetRequiredService<CommandExecutionContext>());
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));
        return services;
    }

    public static IServiceCollection AddMediatRForAssembly<TMarker>(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        var markerAssembly = typeof(TMarker).Assembly;
        var entryAssembly = Assembly.GetEntryAssembly()
            ?? throw new InvalidOperationException("The entry assembly could not be determined.");

        services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssemblies(markerAssembly, entryAssembly);
            configuration.AddOpenBehavior(typeof(LoggingBehavior<,>));
            configuration.AddOpenBehavior(typeof(ValidationBehavior<,>));
            configuration.NotificationPublisherType = typeof(OrderedNotificationPublisher);
        });

        return services.AddCommandTransactions();
    }
}

using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Builder;

namespace Egma.Template.Application.Extensions;

using Marker;
using Abstractions.Behaviors;
using Abstractions.Messaging.Commands;
using Abstractions.Messaging.Publisher;
using Extensions.Options;
using System.Reflection;

[ExcludeFromCodeCoverage]
public static class ServiceCollectionExtensions
{
    public static void AddApplication(this WebApplicationBuilder builder)
    {
        builder.Services.AddAppOptions();
        builder.AddMediatR();
        builder.Services.AddValidatorsFromAssemblyContaining<IAssemblyMarkerApplication>();
    }

    private static void AddMediatR(this WebApplicationBuilder builder)
    {
        builder.Services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssemblies(
            Assembly.GetExecutingAssembly(),
            Assembly.GetAssembly(typeof(IAssemblyMarkerApplication))!,
            Assembly.GetEntryAssembly()!
        );

            configuration.AddOpenBehavior(typeof(LoggingBehavior<,>));
            configuration.AddOpenBehavior(typeof(ValidationBehavior<,>));

            // Handlers run one after the other, ordered by [DomainEventHandlerOrder] then type name (not scan order).
            configuration.NotificationPublisherType = typeof(OrderedNotificationPublisher);
        });
        builder.Services.AddCommandTransactions();
    }

    /// <summary>
    /// Commits successful commands once their handler returns (handlers only modify tracked entities).
    /// Must be called after <c>AddMediatR</c> so that the transaction is the innermost behavior.
    /// </summary>
    public static IServiceCollection AddCommandTransactions(this IServiceCollection services)
    {
        services.AddScoped<CommandExecutionContext>();
        services.AddScoped<IPostCommitResponse>(provider => provider.GetRequiredService<CommandExecutionContext>());
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));
        return services;
    }

    private static void AddAppOptions(this IServiceCollection serviceCollection)
    {
        serviceCollection
          .AddOptions<AppOptions>()
          .BindConfiguration(AppOptions.ConfigurationSectionKey)
          .ValidateDataAnnotations()
          .ValidateOnStart();
    }

}

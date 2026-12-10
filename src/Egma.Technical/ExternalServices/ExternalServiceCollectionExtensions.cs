using Egma.Technical.Abstractions.ExternalServices;
using Refit;

namespace Egma.Technical.ExternalServices;

public static class ExternalServiceCollectionExtensions
{
    public static IHttpClientBuilder AddExternalService<TService>(
        this IServiceCollection services,
        IConfigurationSection configuration,
        RefitSettings? refitSettings = null,
        bool useOAuth2 = true)
        where TService : class, IExternalService
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        if (!typeof(TService).IsInterface)
            throw new ArgumentException("The external service must be a Refit interface.", nameof(TService));

        if (!Uri.TryCreate(configuration["BaseUrl"], UriKind.Absolute, out var baseAddress)
            || (baseAddress.Scheme != Uri.UriSchemeHttps && baseAddress.Scheme != Uri.UriSchemeHttp))
            throw new InvalidOperationException($"Configuration '{configuration.Path}:BaseUrl' must be an absolute HTTP or HTTPS URL.");

        var oauth2 = useOAuth2 ? configuration.GetRequiredSection("OAuth2") : null;
        if (oauth2 is not null)
        {
            var httpClientName = oauth2["httpClientName"] ?? AuthTokenRepository.HttpClientName;
            services.AddAuthTokenRepository(httpClientName);
        }

        var builder = services.AddRefitClient<TService>(refitSettings)
            .ConfigureHttpClient(client => client.BaseAddress = baseAddress)
            .AddHttpMessageHandler(provider => new ExternalServiceObservabilityHandler(
                configuration.Path, provider.GetRequiredService<ILogger<ExternalServiceObservabilityHandler>>()))
            .AddHttpMessageHandler(() => new ExternalServiceCorrelationHandler());
        if (oauth2 is not null)
            builder.AddHttpMessageHandler(provider => new ExternalServiceAuthorizationHandler(
                provider.GetRequiredService<IAuthTokenRepository>(), oauth2, configuration.Path));
        return builder;
    }
}

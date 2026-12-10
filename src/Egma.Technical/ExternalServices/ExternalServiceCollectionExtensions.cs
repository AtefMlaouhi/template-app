using Egma.Technical.Abstractions.ExternalServices;
using Refit;

namespace Egma.Technical.ExternalServices;

public static class ExternalServiceCollectionExtensions
{
    public static IHttpClientBuilder AddExternalService<TService>(
        this IServiceCollection services,
        IConfigurationSection configuration,
        RefitSettings? refitSettings = null)
        where TService : class, IExternalService
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);

        ValidateServiceType<TService>();
        var baseAddress = GetBaseAddress(configuration);
        var requestTimeout = GetRequestTimeout(configuration);
        var oauth2 = ConfigureOAuth2(services, configuration);

        var builder = services.AddRefitClient<TService>(refitSettings)
            .ConfigureHttpClient(client =>
            {
                client.BaseAddress = baseAddress;
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            .AddHttpMessageHandler(provider => new ExternalServiceObservabilityHandler(
                configuration.Path, provider.GetRequiredService<ILogger<ExternalServiceObservabilityHandler>>()))
            .AddHttpMessageHandler(provider => new ExternalServiceErrorHandler(
                configuration.Path, requestTimeout, provider.GetRequiredService<ILogger<ExternalServiceErrorHandler>>()))
            .AddHttpMessageHandler(() => new ExternalServiceCorrelationHandler());
        return AddAuthorizationHandler(builder, oauth2, configuration.Path);
    }

    private static void ValidateServiceType<TService>()
        where TService : class, IExternalService
    {
        if (!typeof(TService).IsInterface)
            throw new ArgumentException("The external service must be a Refit interface.", nameof(TService));
    }

    private static Uri GetBaseAddress(IConfigurationSection configuration)
    {
        if (!Uri.TryCreate(configuration["BaseUrl"], UriKind.Absolute, out var baseAddress)
            || (baseAddress.Scheme != Uri.UriSchemeHttps && baseAddress.Scheme != Uri.UriSchemeHttp))
            throw new InvalidOperationException(
                $"Configuration '{configuration.Path}:BaseUrl' must be an absolute HTTP or HTTPS URL.");

        return baseAddress;
    }

    private static TimeSpan GetRequestTimeout(IConfigurationSection configuration)
    {
        var requestTimeout = configuration.GetValue<TimeSpan?>("Timeout") ?? TimeSpan.FromSeconds(100);
        if (requestTimeout != Timeout.InfiniteTimeSpan
            && (requestTimeout <= TimeSpan.Zero || requestTimeout.TotalMilliseconds > int.MaxValue))
            throw new InvalidOperationException(
                $"Configuration '{configuration.Path}:Timeout' must be positive and no greater than Int32.MaxValue milliseconds, or infinite.");

        return requestTimeout;
    }

    private static IConfigurationSection? ConfigureOAuth2(
        IServiceCollection services,
        IConfigurationSection configuration)
    {
        if (configuration.GetValue<bool?>("UseOAuth2") == false)
            return null;

        var oauth2 = configuration.GetRequiredSection("OAuth2");
        var httpClientName = oauth2["httpClientName"] ?? AuthTokenRepository.HttpClientName;
        services.AddAuthTokenRepository(httpClientName);
        return oauth2;
    }

    private static IHttpClientBuilder AddAuthorizationHandler(
        IHttpClientBuilder builder,
        IConfigurationSection? oauth2,
        string configurationPath)
        => oauth2 is null
            ? builder
            : builder.AddHttpMessageHandler(provider => new ExternalServiceAuthorizationHandler(
                provider.GetRequiredService<IAuthTokenRepository>(), oauth2, configurationPath));
}

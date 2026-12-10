using Egma.Technical.Abstractions.ExternalServices;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Egma.Technical.ExternalServices;

public static class AuthTokenServiceCollectionExtensions
{
    public static IHttpClientBuilder AddAuthTokenRepository(this IServiceCollection services)
        => services.AddAuthTokenRepository(AuthTokenRepository.HttpClientName);

    public static IHttpClientBuilder AddAuthTokenRepository(this IServiceCollection services, string httpClientName)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(httpClientName);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IAuthTokenRepository, AuthTokenRepository>();
        return services.AddHttpClient(httpClientName);
    }
}

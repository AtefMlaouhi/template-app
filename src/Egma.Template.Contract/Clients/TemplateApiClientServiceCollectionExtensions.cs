using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Refit;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Egma.Template.Contract.Clients;

using Items;

public static class TemplateApiClientServiceCollectionExtensions
{
    public static IServiceCollection AddTemplateApiClients(
        this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(TemplateApiClientOptions.SectionName);
        var baseUrl = section[nameof(TemplateApiClientOptions.BaseUrl)];
        var bearerToken = section[nameof(TemplateApiClientOptions.BearerToken)];

        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseAddress))
        {
            throw new InvalidOperationException(
                $"Configuration '{TemplateApiClientOptions.SectionName}:BaseUrl' must be an absolute URL.");
        }

        if (string.IsNullOrWhiteSpace(bearerToken))
        {
            throw new InvalidOperationException(
                $"Configuration '{TemplateApiClientOptions.SectionName}:BearerToken' is required.");
        }

        var refitSettings = new RefitSettings
        {
            AuthorizationHeaderValueGetter = (_, _) => Task.FromResult(bearerToken),
            ContentSerializer = new SystemTextJsonContentSerializer(new JsonSerializerOptions(JsonSerializerDefaults.Web)
            {
                Converters = { new JsonStringEnumConverter() }
            })
        };

        services.AddRefitClient<IItemsApiClient>(refitSettings)
            .ConfigureHttpClient(client => client.BaseAddress = baseAddress);

        return services;
    }
}
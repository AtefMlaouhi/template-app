using Asp.Versioning;

namespace Egma.Technical.Http;

public static class ApiGroupEndpointsExtensions
{
    public const string DefaultVersionedPrefix = "/v{version:apiVersion}/api";

    public static void MapVersionedEndpoints<TEndpoint>(this WebApplication app, int endpointVersion, string prefix = DefaultVersionedPrefix)
        where TEndpoint : IEndpoint
    {
        var apiVersionSet = app.NewApiVersionSet()
            .HasApiVersion(new ApiVersion(endpointVersion))
            .ReportApiVersions()
            .Build();

        var apiVersionGroup = app.MapGroup(prefix)
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(endpointVersion);

        var endpoints = app.Services.GetRequiredService<IEnumerable<IEndpoint>>().OfType<TEndpoint>();
        foreach (var endpoint in endpoints)
        {
            endpoint.MapEndpoint(apiVersionGroup);
        }
    }
}

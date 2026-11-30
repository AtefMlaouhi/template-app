using Asp.Versioning;

namespace Egma.Template.Api.Extensions.EndPointExtensions;

using Egma.Template.Api.Features;

[ExcludeFromCodeCoverage]
internal static class ApiGroupEndpointsExtensions
{
    private const string PrefixApi = "/v{version:apiVersion}/api";

    internal static void MapEndpoints(this WebApplication app)
    {
        MapEndpoints<IV1Endpoint>(app, 1);
    }


    private static void MapEndpoints<Endpoint>(WebApplication app, int endpointVersion) where Endpoint : IEndpoint
    {
        var apiVersionSet = app.NewApiVersionSet()
            .HasApiVersion(new ApiVersion(endpointVersion))
            .ReportApiVersions()
            .Build();

        var apiVersionGroup = app.MapGroup(PrefixApi)
            .WithApiVersionSet(apiVersionSet)
            .MapToApiVersion(endpointVersion);

        var endpoints = app.Services.GetRequiredService<IEnumerable<IEndpoint>>().OfType<Endpoint>();
        foreach (var endpoint in endpoints)
        {
            endpoint.MapEndpoint(apiVersionGroup);
        }
    }
}

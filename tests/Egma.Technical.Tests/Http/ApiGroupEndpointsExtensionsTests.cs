using Egma.Technical.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Egma.Technical.Tests.Http;

public class ApiGroupEndpointsExtensionsTests
{
    [Fact]
    public async Task MapVersionedEndpoints_MapsOnlyRequestedEndpointType()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddApiVersioning();
        builder.Services.AddSingleton<IEndpoint, V1Endpoint>();
        builder.Services.AddSingleton<IEndpoint, OtherEndpoint>();
        await using var app = builder.Build();
        app.MapVersionedEndpoints<V1Endpoint>(1);
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        Assert.Equal("v1", await client.GetStringAsync("/v1/api/sample"));
        using var missing = await client.GetAsync("/v1/api/other");
        Assert.Equal(System.Net.HttpStatusCode.NotFound, missing.StatusCode);
    }

    private sealed class V1Endpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder routeBuilder) => routeBuilder.MapGet("/sample", () => "v1");
    }

    private sealed class OtherEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder routeBuilder) => routeBuilder.MapGet("/other", () => "other");
    }
}

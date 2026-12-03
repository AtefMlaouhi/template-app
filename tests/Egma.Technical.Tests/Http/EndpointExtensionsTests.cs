using Egma.Technical.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Swashbuckle.AspNetCore.Annotations;

namespace Egma.Technical.Tests.Http;

public class EndpointExtensionsTests
{
    [Fact]
    public async Task Extensions_ApplyEndpointMetadata()
    {
        var builder = WebApplication.CreateBuilder();
        await using var app = builder.Build();
        var route = app.MapPost("/items", (SampleBody _) => Results.Ok())
            .AcceptApplicationJson<SampleBody>()
            .Produces400And500AndValidationErrors()
            .WithName("create-item", "Create item", "Create an item");
        EndpointExtensions.WithOpenApi(route, "Summary", "Description");

        var endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(s => s.Endpoints).Single();
        Assert.Equal("create-item", endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName);
        Assert.Equal("Create item", endpoint.DisplayName);
        Assert.Equal("Create an item", endpoint.Metadata.GetMetadata<SwaggerOperationAttribute>()?.Summary);
        Assert.Equal("Summary", endpoint.Metadata.GetMetadata<IEndpointSummaryMetadata>()?.Summary);
        Assert.Equal("Description", endpoint.Metadata.GetMetadata<IEndpointDescriptionMetadata>()?.Description);
        Assert.Contains(endpoint.Metadata.GetOrderedMetadata<IAcceptsMetadata>(), m => m.ContentTypes.Contains("application/json"));
        var statuses = endpoint.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>().Select(m => m.StatusCode);
        Assert.Contains(400, statuses);
        Assert.Contains(409, statuses);
        Assert.Contains(500, statuses);
    }

    [Fact]
    public async Task WithName_UsesDisplayNameAsDefaultDescription()
    {
        var builder = WebApplication.CreateBuilder();
        await using var app = builder.Build();
        app.MapGet("/items", () => Results.Ok()).WithName("list-items", "List items", null);
        var endpoint = ((IEndpointRouteBuilder)app).DataSources.SelectMany(s => s.Endpoints).Single();
        Assert.Equal("List items", endpoint.Metadata.GetMetadata<SwaggerOperationAttribute>()?.Summary);
    }

    [Fact]
    public void WithEndpointDescription_RejectsNullBuilder()
    {
        Assert.Throws<ArgumentNullException>(() => EndpointExtensions.WithEndpointDescription<RouteHandlerBuilder>(null!, "description"));
    }

    private sealed record SampleBody(string Value);
}

using Egma.Technical.Http;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.Swagger;

namespace Egma.Technical.Tests.Http;

[Collection("Presentation configuration")]
public class ServiceCollectionExtensionsTests
{
    [Fact]
    public async Task AddPresentation_UsesCallerMetadataAndConfiguredCorsAndOAuthScopes()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["OpenTelemetry:ExportMetrics"] = "false",
            ["OpenTelemetry:ExportTraces"] = "false",
            ["Auth:Authority"] = "https://identity.example/realm",
            ["Auth:Roles:Reader:0"] = "read",
            ["Auth:Roles:User:0"] = "write",
            ["Auth:Roles:Admin:0"] = "admin",
            ["Auth:Scopes:Read:0"] = "items.read",
            ["Auth:Scopes:Write:0"] = "items.write",
            ["Auth:Scopes:Write:1"] = "items.read",
            ["Cors:AllowedOrigins:0"] = "https://frontend.example"
        });
        var info = new OpenApiInfo { Title = "Other Service", Version = "v1", Description = "Other API" };

        builder.AddPresentation("frontend", info, typeof(ServiceCollectionExtensionsTests).Assembly);
        await using var app = builder.Build();

        var cors = app.Services.GetRequiredService<IOptions<CorsOptions>>().Value.GetPolicy("frontend");
        Assert.NotNull(cors);
        Assert.True(cors.IsOriginAllowed("https://frontend.example"));
        Assert.False(cors.IsOriginAllowed("https://other.example"));
        Assert.True(cors.AllowAnyHeader);
        Assert.True(cors.AllowAnyMethod);

        var compression = app.Services.GetRequiredService<IOptions<ResponseCompressionOptions>>().Value;
        Assert.True(compression.EnableForHttps);
        var compressionProvider = app.Services.GetRequiredService<IResponseCompressionProvider>();
        var request = new DefaultHttpContext();
        request.Request.Headers.AcceptEncoding = "br";
        Assert.IsType<BrotliCompressionProvider>(compressionProvider.GetCompressionProvider(request));
        request.Request.Headers.AcceptEncoding = "gzip";
        Assert.IsType<GzipCompressionProvider>(compressionProvider.GetCompressionProvider(request));

        var httpJson = app.Services.GetRequiredService<IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>>().Value.SerializerOptions;
        var mvcJson = app.Services.GetRequiredService<IOptions<Microsoft.AspNetCore.Mvc.JsonOptions>>().Value.JsonSerializerOptions;
        Assert.Equal(JsonIgnoreCondition.WhenWritingNull, httpJson.DefaultIgnoreCondition);
        Assert.Equal(JsonIgnoreCondition.WhenWritingNull, mvcJson.DefaultIgnoreCondition);
        Assert.Contains(httpJson.Converters, converter => converter is JsonStringEnumConverter);
        Assert.Contains(mvcJson.Converters, converter => converter is JsonStringEnumConverter);

        var document = app.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");
        Assert.Equal("Other Service", document.Info.Title);
        Assert.Equal("Other API", document.Info.Description);
        Assert.NotNull(document.Components);
        Assert.NotNull(document.Components.SecuritySchemes);
        var scheme = Assert.IsType<OpenApiSecurityScheme>(document.Components.SecuritySchemes["oauth2"]);
        var flow = scheme.Flows!.AuthorizationCode!;
        Assert.Equal(new Uri("https://identity.example/realm/protocol/openid-connect/auth"), flow.AuthorizationUrl);
        Assert.Equal(new Uri("https://identity.example/realm/protocol/openid-connect/token"), flow.TokenUrl);
        Assert.NotNull(flow.Scopes);
        Assert.Equal("Read", flow.Scopes["items.read"]);
        Assert.Equal("Write", flow.Scopes["items.write"]);
        Assert.Equal(2, flow.Scopes.Count);
    }

    [Fact]
    public async Task AddPresentation_WithoutConfiguredOrigins_DoesNotAllowAnyOrigin()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["OpenTelemetry:ExportMetrics"] = "false",
            ["OpenTelemetry:ExportTraces"] = "false",
            ["Auth:Authority"] = "https://identity.example"
        });
        builder.AddPresentation("frontend", new OpenApiInfo { Title = "API", Version = "v1" },
            typeof(ServiceCollectionExtensionsTests).Assembly);
        builder.Configuration.Sources.Clear();
        await using var app = builder.Build();

        var cors = app.Services.GetRequiredService<IOptions<CorsOptions>>().Value.GetPolicy("frontend");
        Assert.NotNull(cors);
        Assert.False(cors.AllowAnyOrigin);
        Assert.False(cors.IsOriginAllowed("https://frontend.example"));
    }

    [CollectionDefinition("Presentation configuration", DisableParallelization = true)]
    public class PresentationConfigurationCollection;

    [Fact]
    public void AddEndpoints_RegistersOnlyConcreteEndpointsFromSuppliedAssemblyOnce()
    {
        var builder = WebApplication.CreateBuilder();

        builder.AddEndpoints(typeof(ServiceCollectionExtensionsTests).Assembly);
        builder.AddEndpoints(typeof(ServiceCollectionExtensionsTests).Assembly);

        var descriptors = builder.Services
            .Where(service => service.ServiceType == typeof(IEndpoint) && service.ImplementationType == typeof(SampleEndpoint))
            .ToArray();
        var registration = Assert.Single(descriptors);
        Assert.Equal(ServiceLifetime.Transient, registration.Lifetime);
        Assert.DoesNotContain(builder.Services, service => service.ImplementationType == typeof(AbstractEndpoint));
    }

    public sealed class SampleEndpoint : IEndpoint
    {
        public void MapEndpoint(IEndpointRouteBuilder routeBuilder) { }
    }

    public abstract class AbstractEndpoint : IEndpoint
    {
        public abstract void MapEndpoint(IEndpointRouteBuilder routeBuilder);
    }
}

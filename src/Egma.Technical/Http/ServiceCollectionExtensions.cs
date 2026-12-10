using Asp.Versioning;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Swashbuckle.AspNetCore.SwaggerGen;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.OpenApi;
using System.Text.Json.Serialization;
using System.Reflection;

namespace Egma.Technical.Http;

using Egma.Technical.Swagger;
using Egma.Technical.Logging;
using Egma.Technical.Observability;
using Egma.Technical.Authorizations;
using Egma.Technical.Configurations;
using Egma.Technical.Exceptions;

public static class ServiceCollectionExtensions
{
    private const string OAuth2SecurityScheme = "oauth2";

    public static void AddApiHost(this WebApplicationBuilder builder)
    {
        builder.WebHost.UseKestrel(options => options.AddServerHeader = false);
        builder.Host.UseDefaultServiceProvider(options =>
        {
            options.ValidateOnBuild = true;
            options.ValidateScopes = true;
        });
    }

    public static void AddPresentation(this WebApplicationBuilder builder, string corsPolicyName, OpenApiInfo swaggerInfo, Assembly presentationAssembly)
        => builder.AddPresentation(corsPolicyName, _ => swaggerInfo, presentationAssembly);

    public static void AddPresentation(this WebApplicationBuilder builder, string corsPolicyName, Func<IConfiguration, OpenApiInfo> createSwaggerInfo, Assembly presentationAssembly)
    {
        builder.AddConfigurationOverrides();
        builder.AddLogging();
        builder.AddTelemetry();
        builder.AddCompression();
        builder.AddCors(corsPolicyName);
        builder.AddHttpResponseCompression();
        builder.InitializeJwtSecurity();
        builder.Services.AddEndpointsApiExplorer();
        builder.AddSwaggerGen(createSwaggerInfo(builder.Configuration), presentationAssembly);
        builder.AddApiVersioning();
        builder.AddJsonStringEnumConverters();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddMemoryCache();
        builder.Services.AddAntiforgery();
        builder.Services.AddHealthChecks();
        builder.Services.AddExceptionHandling();
    }

    private static void AddCors(this WebApplicationBuilder builder, string corsPolicyName)
    {
        builder.Services.AddCors(options =>
        {
            options.AddPolicy(
          corsPolicyName,
          policy => policy
              // Only the configured front-end origins (Cors:AllowedOrigins), never any origin.
              .WithOrigins(builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
              .AllowAnyHeader()
              .AllowAnyMethod());

        });
    }

    private static void AddHttpResponseCompression(this WebApplicationBuilder builder)
    {
        builder.Services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
            options.MimeTypes = ResponseCompressionDefaults.MimeTypes;
        });
    }

    public static void AddEndpoints(this WebApplicationBuilder builder, Assembly presentationAssembly)
    {
        var endpoints = presentationAssembly
            .DefinedTypes
            .Where(type => type is { IsAbstract: false, IsInterface: false } && type.IsAssignableTo(typeof(IEndpoint)))
            .Select(type => ServiceDescriptor.Transient(typeof(IEndpoint), type))
            .ToArray();

        builder.Services.TryAddEnumerable(endpoints);
    }

    private static void AddSwaggerGen(this WebApplicationBuilder builder, OpenApiInfo swaggerInfo, Assembly presentationAssembly)
    {
        var authOptions = builder.Configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>() ?? new AuthOptions();
        // OpenAPI expects "scope -> description": every configured scope, described by its group name.
        var scopes = authOptions.Scopes
            .SelectMany(group => group.Value.Select(scope => (Scope: scope, Description: group.Key)))
            .DistinctBy(item => item.Scope)
            .ToDictionary(item => item.Scope, item => item.Description);
        builder.Services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();

        builder.Services.AddSwaggerGen(options =>
        {
            options.CustomSchemaIds(x => (x.FullName ?? x.Name).Replace('+', '.').Replace('.', '_'));
            options.AddSecurityDefinition(OAuth2SecurityScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.OAuth2,
                Flows = new OpenApiOAuthFlows
                {
                    AuthorizationCode = new OpenApiOAuthFlow
                    {
                        AuthorizationUrl = authOptions.AuthorizationEndpoint,
                        TokenUrl = authOptions.TokenEndpoint,
                        Scopes = scopes
                    }
                }
            });
            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
                    {
                      {
                          new OpenApiSecuritySchemeReference(OAuth2SecurityScheme, document),
                          [.. scopes.Keys]
                      }
                });

            options.SwaggerDoc("v1", swaggerInfo);

            var xmlFilename = $"{presentationAssembly.GetName().Name}.xml";
            if (File.Exists(Path.Combine(AppContext.BaseDirectory, xmlFilename)))
            {
                options.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, xmlFilename));
            }
        });
    }

    private static void AddApiVersioning(this WebApplicationBuilder builder)
    {
        builder.Services
          .AddApiVersioning(options =>
          {
              options.DefaultApiVersion = new ApiVersion(1);
              options.ReportApiVersions = true;
              options.AssumeDefaultVersionWhenUnspecified = true;
              options.ApiVersionReader = ApiVersionReader.Combine(
            new UrlSegmentApiVersionReader(),
            new QueryStringApiVersionReader("api-version"),
            new HeaderApiVersionReader("X-Version"),
            new MediaTypeApiVersionReader("x-version"));
          })
          .AddApiExplorer(options =>
          {
              options.GroupNameFormat = "'v'VVV";
              options.SubstituteApiVersionInUrl = true;
          });

        builder.Services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();
        builder.Services.AddMvc();
        builder.Services.AddMvcCore().AddApiExplorer();
    }

    internal static void AddConfigurationOverrides(this WebApplicationBuilder builder)
    {
        builder.Configuration.AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.json", optional: true, reloadOnChange: true);
        builder.Configuration.AddJsonFile($"appsettings.{builder.Environment.EnvironmentName}.secrets.json", optional: true, reloadOnChange: true);
        builder.Configuration.AddEnvironmentVariables();
    }

    private static void AddCompression(this WebApplicationBuilder builder)
    {
        builder.Services.AddResponseCompression(options =>
        {
            options.EnableForHttps = true;
            options.Providers.Add<BrotliCompressionProvider>();
            options.Providers.Add<GzipCompressionProvider>();
            options.MimeTypes = ResponseCompressionDefaults.MimeTypes;
        });
    }

    private static void AddJsonStringEnumConverters(this WebApplicationBuilder builder)
    {
        builder.Services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
            options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        });

        builder.Services.Configure<JsonOptions>(options =>
        {
            options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
            options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        });
    }
}

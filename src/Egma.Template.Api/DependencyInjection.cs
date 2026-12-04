namespace Egma.Template.Api;

using Infrastructure.Extensions;
using Egma.Technical.Extensions;
using Egma.Technical.Jobs;
using Egma.Technical.Http;
using Egma.Technical.Health;
using Extensions;
using Features;
using Application.Extensions;
using Egma.Template.Api.Marker;
using Microsoft.OpenApi;

[ExcludeFromCodeCoverage]
internal static class DependencyInjection
{
    internal static void AddApi(this WebApplicationBuilder builder, string corsPolicyName)
    {
        builder.AddApiHost();
        var presentationAssembly = typeof(IAssemblyMarkerPresentation).Assembly;
        builder.AddPresentation(corsPolicyName, configuration =>
            configuration.GetRequiredSection("OpenApi").Get<OpenApiInfo>()
            ?? throw new InvalidOperationException("Configuration 'OpenApi' must contain Swagger metadata."),
            presentationAssembly);
        builder.AddApplication();
        builder.AddInfrastructure(builder.Configuration);
        builder.AddBackgroundJobs();
        builder.AddBackgroundJobDashboardAuthentication();
        builder.AddHealthCheckBrowserAuthentication();
        builder.AddEndpoints(presentationAssembly);
    }

    internal static void UseApi(this WebApplication app, string corsPolicyName)
    {
        app.Services.ApplyMigrations((app.Environment.IsDevelopment() || app.Environment.IsLocalhostDevelopment()));
        app.UseApiPresentation(corsPolicyName);
        app.UseBackgroundJobs();
        app.UseRecurringJobs();
        app.MapVersionedEndpoints<IV1Endpoint>(1);
    }

    internal static void UseApiPresentation(this WebApplication app, string corsPolicyName)
    {
        var swaggerUiName = app.Configuration["OpenApi:SwaggerUiName"];
        if (string.IsNullOrWhiteSpace(swaggerUiName))
            throw new InvalidOperationException("Configuration 'OpenApi:SwaggerUiName' must not be empty.");

        var welcomePage = app.Configuration.GetRequiredSection("WelcomePage");
        app.UsePresentation(corsPolicyName, swaggerUiName, options => welcomePage.Bind(options));
    }
}

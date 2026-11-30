namespace Egma.Template.Api;

using Infrastructure.Extensions;
using Infrastructure.Configurations;
using Extensions;
using Extensions.EndPointExtensions;
using Extensions.Loggings;
using Middleware;
using Application.Extensions;
using Extensions.Pages;
using Extensions.Observability;

[ExcludeFromCodeCoverage]
internal static class DependencyInjection
{
    internal static void AddApi(this WebApplicationBuilder builder, string corsPolicyName)
    {
        builder.WebHost.UseKestrel(opt => opt.AddServerHeader = false);
        // Every environment: a missing or mis-scoped registration fails at startup, not on the first request using it.
        builder.Host.UseDefaultServiceProvider(options =>
        {
            options.ValidateOnBuild = true;
            options.ValidateScopes = true;
        });
        builder.AddPresentation(corsPolicyName);
        builder.AddApplication();
        builder.AddInfrastructure(builder.Configuration);
        builder.AddBackgroundJobs();
        builder.AddBackgroundJobDashboardAuthentication();
        builder.AddEndpoints();
    }

    internal static void UseApi(this WebApplication app, string corsPolicyName)
    {
        app.Services.ApplyMigrations((app.Environment.IsDevelopment() || app.Environment.IsLocalhostDevelopment()));
        app.UseLogEnricher();
        app.UseHeaderPropagation();
        app.UseRequestLogging();
        app.UseExceptionHandler();
        app.UseSwagger();
        if (!app.Environment.IsDevelopment() && !app.Environment.IsLocalhostDevelopment())
        {
            app.UseHttpsRedirection();
        }
        app.UseAntiforgery();
        app.MapHealthChecks(ObservabilityConstants.HEALTH_READY_PATH).AllowAnonymous();
        app.UseTelemetry();
        app.UseCors(corsPolicyName);
        app.UseStaticFiles();
        app.UseWelcomePage(options =>
        {
            options.Title = "Egma Template";
            options.ServiceName = "Egma.Template.Api";
            options.HasApiDescription = true;
            options.JobsOptions = WelcomePageOptions.HangfireOptions;
        });
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseResponseCompression();
        app.UseBackgroundJobs();
        app.UseRecurringJobs();
        app.MapEndpoints();
    }

    private static void UseSwagger(this WebApplication app)
    {
        app.UseSwagger(c =>
         {
             c.OpenApiVersion = Microsoft.OpenApi.OpenApiSpecVersion.OpenApi3_0;
         });
        if (app.Environment.IsDevelopment() || app.Environment.IsLocalhostDevelopment())
        {
            app.UseSwaggerUI(options =>
              {
                  options.SwaggerEndpoint("/swagger/v1/swagger.json", "Egma Template API V1");
                  options.DisplayOperationId();
                  options.DisplayRequestDuration();
                  options.OAuthClientId(app.Configuration[$"{AuthOptions.SectionName}:{nameof(AuthOptions.ClientId)}"]);
                  options.OAuthClientSecret(app.Configuration[$"{AuthOptions.SectionName}:{nameof(AuthOptions.ClientSecret)}"]);
                  options.OAuthUsePkce();
              });
        }
    }

}

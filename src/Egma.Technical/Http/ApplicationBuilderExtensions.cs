using Egma.Technical.Configurations;
using Egma.Technical.Extensions;
using Egma.Technical.Extensions.Pages;
using Egma.Technical.Logging;
using Egma.Technical.Middlewares;
using Egma.Technical.Observability;
using Microsoft.OpenApi;
using WelcomePageOptions = Egma.Technical.Extensions.Pages.WelcomePageOptions;

namespace Egma.Technical.Http;

public static class ApplicationBuilderExtensions
{
    public static void UsePresentation(
        this WebApplication app,
        string corsPolicyName,
        string swaggerUiName,
        Action<WelcomePageOptions> configureWelcomePage)
    {
        app.UseLogEnricher();
        app.UseHeaderPropagation();
        app.UseRequestLogging();
        app.UseExceptionHandler();
        app.UsePresentationSwagger(swaggerUiName);
        if (!app.Environment.IsDevelopment() && !app.Environment.IsLocalhostDevelopment())
        {
            app.UseHttpsRedirection();
        }
        app.UseAntiforgery();
        app.MapHealthChecks(ObservabilityConstants.HEALTH_READY_PATH).AllowAnonymous();
        app.UseTelemetry();
        app.UseCors(corsPolicyName);
        app.UseStaticFiles();
        app.UseWelcomePage(configureWelcomePage);
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseResponseCompression();
    }

    private static void UsePresentationSwagger(this WebApplication app, string swaggerUiName)
    {
        app.UseSwagger(options => options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_0);
        if (app.Environment.IsDevelopment() || app.Environment.IsLocalhostDevelopment())
        {
            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/swagger/v1/swagger.json", swaggerUiName);
                options.DisplayOperationId();
                options.DisplayRequestDuration();
                options.OAuthClientId(app.Configuration[$"{AuthOptions.SectionName}:{nameof(AuthOptions.ClientId)}"]);
                options.OAuthClientSecret(app.Configuration[$"{AuthOptions.SectionName}:{nameof(AuthOptions.ClientSecret)}"]);
                options.OAuthUsePkce();
            });
        }
    }
}

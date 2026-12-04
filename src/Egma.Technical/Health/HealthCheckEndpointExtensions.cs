using Egma.Technical.Observability;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;

namespace Egma.Technical.Health;

public static class HealthCheckEndpointExtensions
{
    public static WebApplication MapApplicationHealthChecks(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);

        var rabbitMqHealthCheckEnabled = app.Configuration.GetValue<bool?>("HealthChecks:RabbitMq:Enabled") ?? true;
        var healthCheckOptions = new HealthCheckOptions
        {
            Predicate = check => rabbitMqHealthCheckEnabled || check.Name != "rabbitmq"
        };
        app.MapHealthChecks(ObservabilityConstants.HEALTH_PATH, healthCheckOptions).AllowAnonymous();
        app.MapHealthChecks(ObservabilityConstants.HEALTH_READY_PATH, healthCheckOptions).AllowAnonymous();
        app.MapHealthChecks(
            ObservabilityConstants.HEALTH_DETAILS_PATH,
            new HealthCheckOptions
            {
                Predicate = check => rabbitMqHealthCheckEnabled || check.Name != "rabbitmq",
                ResponseWriter = DetailedHealthCheckResponseWriter.WriteAsync
            }).RequireAuthorization(HealthCheckAuthenticationExtensions.Policy);

        return app;
    }
}

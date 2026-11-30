namespace Egma.Template.Api.Middleware;

[ExcludeFromCodeCoverage]
internal static class MiddlewareExtensions
{
    internal static void UseLogEnricher(this WebApplication app) => app.UseMiddleware<LogEnricherMiddleware>();
}

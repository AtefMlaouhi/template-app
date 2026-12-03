using Microsoft.AspNetCore.Builder;

namespace Egma.Technical.Middlewares;

public static class MiddlewareExtensions
{
    public static void UseLogEnricher(this WebApplication app) => app.UseMiddleware<LogEnricherMiddleware>();
}

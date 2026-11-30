using Microsoft.AspNetCore.Http;

namespace Egma.Template.Infrastructure.Extensions;

using Configurations;

[ExcludeFromCodeCoverage]
public static class HttpContextExtensions
{
    public static string? GetUserIdClaimValue(this HttpContext httpContext) =>
        (httpContext.User.FindFirst(AuthClaimTypes.UserId) ?? httpContext.User.FindFirst(AuthClaimTypes.Subject))?.Value;
}
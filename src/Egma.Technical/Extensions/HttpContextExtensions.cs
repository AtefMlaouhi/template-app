using Microsoft.AspNetCore.Http;

namespace Egma.Technical.Extensions;

using Configurations;

public static class HttpContextExtensions
{
    public static string? GetUserIdClaimValue(this HttpContext httpContext) =>
        (httpContext.User.FindFirst(AuthClaimTypes.UserId) ?? httpContext.User.FindFirst(AuthClaimTypes.Subject))?.Value;
}
using Microsoft.AspNetCore.Http;

namespace Egma.Technical.Extensions;

public static class HttpContextAccessorExtensions
{
    private const string IEgmaTemplateUserId = "IEgmaTemplateSystemUser";

    public static string? GetUserIdClaimValue(this IHttpContextAccessor httpContextAccessor) =>
        httpContextAccessor.HttpContext?.GetUserIdClaimValue();

    public static string GetUserIdOrDefault(this IHttpContextAccessor httpContextAccessor) =>
        httpContextAccessor.GetUserIdClaimValue() ?? IEgmaTemplateUserId;
}
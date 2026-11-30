using Microsoft.AspNetCore.Http;

namespace Egma.Template.Infrastructure.Extensions;

[ExcludeFromCodeCoverage]
internal static class HttpContextAccessorExtensions
{
    private const string IEgmaTemplateUserId = "IEgmaTemplateSystemUser";

    internal static string? GetUserIdClaimValue(this IHttpContextAccessor httpContextAccessor) =>
        httpContextAccessor.HttpContext?.GetUserIdClaimValue();

    internal static string GetUserIdOrDefault(this IHttpContextAccessor httpContextAccessor) =>
        httpContextAccessor.GetUserIdClaimValue() ?? IEgmaTemplateUserId;
}
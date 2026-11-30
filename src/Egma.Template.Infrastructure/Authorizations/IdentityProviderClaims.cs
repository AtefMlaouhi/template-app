using System.Security.Claims;
using System.Text.Json;

namespace Egma.Template.Infrastructure.Authorizations;

using Configurations;

/// <summary>
/// Normalizes Keycloak access tokens: client roles (<c>resource_access.&lt;client&gt;.roles</c>) and realm roles
/// (<c>realm_access.roles</c>) become <see cref="AuthClaimTypes.Role"/> claims, and the configured user id claim is exposed
/// as <see cref="AuthClaimTypes.UserId"/>.
/// </summary>
internal static class IdentityProviderClaims
{
    internal static void Normalize(ClaimsIdentity identity, AuthOptions options)
    {
        var existingRoles = identity.FindAll(AuthClaimTypes.Role).Select(claim => claim.Value).ToHashSet(StringComparer.Ordinal);
        foreach (var role in ReadRoles(identity, options.EffectiveRolesClientIds).Where(existingRoles.Add))
        {
            identity.AddClaim(new Claim(AuthClaimTypes.Role, role));
        }

        if (identity.FindFirst(AuthClaimTypes.UserId) is null
            && (identity.FindFirst(options.UserIdClaimType) ?? identity.FindFirst(AuthClaimTypes.Subject)) is { } userId)
        {
            identity.AddClaim(new Claim(AuthClaimTypes.UserId, userId.Value));
        }
    }

    private static IEnumerable<string> ReadRoles(ClaimsIdentity identity, IReadOnlyList<string> clientIds)
    {
        var resourceAccess = identity.FindFirst("resource_access")?.Value;
        foreach (var role in clientIds.SelectMany(clientId => ReadRoleArray(resourceAccess, clientId)))
        {
            yield return role;
        }

        foreach (var role in ReadRoleArray(identity.FindFirst("realm_access")?.Value, clientId: null))
        {
            yield return role;
        }
    }

    private static IEnumerable<string> ReadRoleArray(string? json, string? clientId)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var container = document.RootElement;
            if (clientId is not null && !container.TryGetProperty(clientId, out container))
            {
                return [];
            }

            return container.TryGetProperty("roles", out var roles) && roles.ValueKind == JsonValueKind.Array
                ? [.. roles.EnumerateArray().Where(role => role.ValueKind == JsonValueKind.String).Select(role => role.GetString()!)]
                : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}

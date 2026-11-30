using System.ComponentModel.DataAnnotations;

namespace Egma.Template.Infrastructure.Configurations;

[ExcludeFromCodeCoverage]
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    [Required]
    public string Authority { get; set; } = string.Empty;
    [Required]
    public string Audience { get; set; } = string.Empty;
    [Required]
    public string ClientId { get; set; } = string.Empty;
    public string? ClientSecret { get; set; }
    public bool RequireHttpsMetadata { get; set; } = true;
    public string[] RolesClientIds { get; set; } = [];
    public string UserIdClaimType { get; set; } = AuthClaimTypes.UserId;
    public string NameClaimType { get; set; } = "preferred_username";
    public Dictionary<string, string[]> Scopes { get; set; } = [];
    public Dictionary<string, string[]> Roles { get; set; } = [];
    public IReadOnlyList<string> EffectiveRolesClientIds => RolesClientIds.Length > 0 ? RolesClientIds : [ClientId];
    public Uri AuthorizationEndpoint => new($"{Authority.TrimEnd('/')}/protocol/openid-connect/auth");
    public Uri TokenEndpoint => new($"{Authority.TrimEnd('/')}/protocol/openid-connect/token");
}

public static class AuthClaimTypes
{
    public const string UserId = "userid";
    public const string Subject = "sub";
    public const string Role = "roles";
}

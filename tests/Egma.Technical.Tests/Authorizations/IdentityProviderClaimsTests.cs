using System.Security.Claims;
using Egma.Technical.Authorizations;
using Egma.Technical.Configurations;

namespace Egma.Technical.Tests.Authorizations;

public class IdentityProviderClaimsTests
{
    [Fact]
    public void Normalize_CombinesConfiguredClientAndRealmRolesWithoutDuplicates()
    {
        var identity = new ClaimsIdentity([
            new Claim(AuthClaimTypes.Role, "existing"),
            new Claim("resource_access", """{"api":{"roles":["read","existing",1]},"other":{"roles":["write","read"]},"ignored":{"roles":["admin"]}}"""),
            new Claim("realm_access", """{"roles":["realm","write"]}"""),
            new Claim("employee_id", "user-42"),
            new Claim(AuthClaimTypes.Subject, "subject")
        ]);
        var options = new AuthOptions { UserIdClaimType = "employee_id", RolesClientIds = ["api", "other"] };

        IdentityProviderClaims.Normalize(identity, options);
        IdentityProviderClaims.Normalize(identity, options);

        Assert.Equal(new[] { "existing", "read", "write", "realm" },
            identity.FindAll(AuthClaimTypes.Role).Select(claim => claim.Value));
        Assert.Equal("user-42", identity.FindFirst(AuthClaimTypes.UserId)?.Value);
    }

    [Fact]
    public void Normalize_UsesDefaultClientAndSubject_WithoutReplacingExistingUserId()
    {
        var identity = new ClaimsIdentity([
            new Claim("resource_access", """{"api":{"roles":["read"]}}"""),
            new Claim(AuthClaimTypes.Subject, "subject")
        ]);
        var options = new AuthOptions { ClientId = "api" };
        IdentityProviderClaims.Normalize(identity, options);
        Assert.Equal("subject", identity.FindFirst(AuthClaimTypes.UserId)?.Value);
        Assert.Equal("read", Assert.Single(identity.FindAll(AuthClaimTypes.Role)).Value);

        var existing = new ClaimsIdentity([
            new Claim(AuthClaimTypes.UserId, "existing"),
            new Claim(AuthClaimTypes.Subject, "subject")
        ]);
        IdentityProviderClaims.Normalize(existing, options);
        Assert.Equal("existing", Assert.Single(existing.FindAll(AuthClaimTypes.UserId)).Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{broken")]
    [InlineData("""{"api":{"roles":"not-an-array"}}""")]
    [InlineData("""{"another-client":{"roles":["read"]}}""")]
    public void Normalize_IgnoresAbsentOrInvalidRoleClaims(string resourceAccess)
    {
        var identity = new ClaimsIdentity([new Claim("resource_access", resourceAccess)]);
        IdentityProviderClaims.Normalize(identity, new AuthOptions { ClientId = "api" });
        Assert.Empty(identity.FindAll(AuthClaimTypes.Role));
        Assert.Null(identity.FindFirst(AuthClaimTypes.UserId));
    }
}

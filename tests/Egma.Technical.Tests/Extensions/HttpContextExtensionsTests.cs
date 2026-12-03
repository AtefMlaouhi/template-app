using System.Security.Claims;
using Egma.Technical.Configurations;
using Egma.Technical.Extensions;
using Microsoft.AspNetCore.Http;

namespace Egma.Technical.Tests.Extensions;

public class HttpContextExtensionsTests
{
    [Fact]
    public void GetUserIdClaimValue_PrefersUserIdClaim_ThenSubject()
    {
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(AuthClaimTypes.Subject, "subject"),
                new Claim(AuthClaimTypes.UserId, "user")
            ]))
        };
        Assert.Equal("user", context.GetUserIdClaimValue());

        context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AuthClaimTypes.Subject, "subject")]));
        Assert.Equal("subject", context.GetUserIdClaimValue());

        context.User = new ClaimsPrincipal();
        Assert.Null(context.GetUserIdClaimValue());
    }
}

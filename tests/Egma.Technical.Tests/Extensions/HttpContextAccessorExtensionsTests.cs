using System.Security.Claims;
using Egma.Technical.Configurations;
using Egma.Technical.Extensions;
using Microsoft.AspNetCore.Http;

namespace Egma.Technical.Tests.Extensions;

public class HttpContextAccessorExtensionsTests
{
    [Fact]
    public void GetUserIdOrDefault_UsesClaimOrSystemDefault()
    {
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(AuthClaimTypes.UserId, "user")]))
        };
        var accessor = new HttpContextAccessor { HttpContext = context };
        Assert.Equal("user", accessor.GetUserIdOrDefault());
        context.User = new ClaimsPrincipal();
        Assert.Equal("IEgmaTemplateSystemUser", accessor.GetUserIdOrDefault());
        accessor.HttpContext = null;
        Assert.Equal("IEgmaTemplateSystemUser", accessor.GetUserIdOrDefault());
    }
}

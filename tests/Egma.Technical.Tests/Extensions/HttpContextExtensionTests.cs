using Egma.Technical.Extensions;
using Microsoft.AspNetCore.Http;

namespace Egma.Technical.Tests.Extensions;

public class HttpContextExtensionTests
{
    [Fact]
    public void GetValueFromHeader_MatchesCaseInsensitively()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Correlation-ID"] = "correlation";
        Assert.Equal("correlation", context.GetValueFromHeader("x-correlation-id"));
        Assert.Null(context.GetValueFromHeader("missing"));
    }

    [Fact]
    public void GetValueFromHeader_WithNullContext_ReturnsEmpty()
    {
        Assert.Equal(string.Empty, HttpContextExtension.GetValueFromHeader(null!, "header"));
    }
}

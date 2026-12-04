using Egma.Technical.Logging;
using Microsoft.AspNetCore.Http;
using Serilog.Events;

namespace Egma.Technical.Tests.Logging;

public sealed class RequestLogLevelTests
{
    [Theory]
    [InlineData(200, "/api/quotes", LogEventLevel.Information)]
    [InlineData(400, "/api/quotes", LogEventLevel.Warning)]
    [InlineData(404, "/api/quotes", LogEventLevel.Warning)]
    [InlineData(499, "/api/quotes", LogEventLevel.Warning)]
    [InlineData(500, "/api/quotes", LogEventLevel.Error)]
    [InlineData(503, "/api/quotes", LogEventLevel.Error)]
    [InlineData(200, "/q/metrics", LogEventLevel.Verbose)]
    [InlineData(200, "/q/health", LogEventLevel.Verbose)]
    [InlineData(200, "/q/health/ready", LogEventLevel.Verbose)]
    [InlineData(200, "/q/healthy", LogEventLevel.Verbose)]
    [InlineData(200, "/Q/Health", LogEventLevel.Verbose)]
    [InlineData(200, "/Q/Health/Ready", LogEventLevel.Verbose)]
    [InlineData(503, "/q/health", LogEventLevel.Error)]
    [InlineData(503, "/q/health/ready", LogEventLevel.Error)]
    [InlineData(503, "/q/healthy", LogEventLevel.Error)]
    public void GetRequestLogLevel_MapsStatusCodeToLevel(int statusCode, string path, LogEventLevel expected)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = path;
        httpContext.Response.StatusCode = statusCode;

        Assert.Equal(expected, WebApplicationLogging.GetRequestLogLevel(httpContext, exception: null));
    }

    [Fact]
    public void GetRequestLogLevel_WithException_ReturnsError()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Response.StatusCode = 200;

        Assert.Equal(LogEventLevel.Error, WebApplicationLogging.GetRequestLogLevel(httpContext, new InvalidOperationException()));
    }
}

public sealed class RequestParamsMaskingTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("?page=2", "?page=***")]
    [InlineData("?access_token=eyJhbGci&email=jane%40doe.com&page=2", "?access_token=***&email=***&page=***")]
    [InlineData("?id=1&id=2&flag", "?id=***&flag=***")]
    public void MaskQueryString_KeepsParameterNamesAndMasksValues(string queryString, string expected)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.QueryString = new QueryString(queryString);

        Assert.Equal(expected, WebApplicationLogging.MaskQueryString(httpContext.Request.Query));
    }
}

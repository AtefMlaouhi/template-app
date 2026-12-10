using System.Runtime.Serialization;
using Egma.Technical.Exceptions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Refit;

namespace Egma.Technical.Tests.Exceptions;

public class ExternalServiceExceptionTests
{
    [Theory]
    [InlineData("Service unavailable", "catalog external service error occurred > 503 > Service unavailable")]
    [InlineData(null, "catalog external service error occurred > 503 > ")]
    public void Constructor_PreservesDetailsAndFormatsMessage(string? description, string expectedMessage)
    {
        var details = new ExternalServiceErrorDetails
        {
            Service = "catalog",
            StatusCode = 503,
            Details = description
        };

        var exception = new ExternalServiceException(details);

        Assert.Same(details, exception.ErrorDetails);
        Assert.Equal(expectedMessage, exception.Message);
    }

    [Fact]
    public void SerializationConstructor_LeavesErrorDetailsUnset()
    {
#pragma warning disable SYSLIB0050
        var info = new SerializationInfo(typeof(ExternalServiceException), new FormatterConverter());
        var exception = new DeserializedExternalServiceException(info, new StreamingContext());
#pragma warning restore SYSLIB0050

        Assert.Null(exception.ErrorDetails);
    }

    [Fact]
    public async Task ExceptionHandler_MapsWrappedOAuth2FailureToBadGateway()
    {
        var details = new ExternalServiceErrorDetails
        {
            Service = "partner",
            Origin = "AuthTokenRepository",
            StatusCode = 502,
            Code = "OAuth2.Unavailable",
            Details = "The OAuth2 access token could not be acquired."
        };
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://partner.example/value");
        var exception = new ApiRequestException(request, request.Method, new RefitSettings(), new ExternalServiceException(details));
        ProblemDetailsContext? written = null;
        var problemDetailsService = Substitute.For<IProblemDetailsService>();
        problemDetailsService.TryWriteAsync(Arg.Any<ProblemDetailsContext>()).Returns(call =>
        {
            written = call.Arg<ProblemDetailsContext>();
            return ValueTask.FromResult(true);
        });
        using var services = new ServiceCollection().AddSingleton(problemDetailsService).BuildServiceProvider();
        var context = new DefaultHttpContext { RequestServices = services };
        var handler = new ExternalServiceExceptionHandler(NullLogger<ExternalServiceExceptionHandler>.Instance);

        Assert.True(await handler.TryHandleAsync(context, exception, CancellationToken.None));

        Assert.Equal(502, context.Response.StatusCode);
        Assert.NotNull(written);
        Assert.Equal(502, written.ProblemDetails.Status);
        Assert.Equal("OAuth2.Unavailable", written.ProblemDetails.Extensions["code"]);
        Assert.Equal("partner", written.ProblemDetails.Extensions["service"]);
    }

    private sealed class DeserializedExternalServiceException(
        SerializationInfo info,
        StreamingContext context) : ExternalServiceException(info, context);
}

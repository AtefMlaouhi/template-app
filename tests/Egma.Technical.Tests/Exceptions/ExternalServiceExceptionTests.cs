using System.Runtime.Serialization;
using Egma.Technical.Exceptions;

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

    private sealed class DeserializedExternalServiceException(
        SerializationInfo info,
        StreamingContext context) : ExternalServiceException(info, context);
}

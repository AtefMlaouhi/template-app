using System.Runtime.Serialization;

namespace Egma.Technical.Exceptions;

[Serializable]
public class ExternalServiceException : Exception
{
    protected ExternalServiceException(SerializationInfo serializationInfo, StreamingContext streamingContext)
    {
        ErrorDetails = null!;
    }

    public ExternalServiceException(ExternalServiceErrorDetails errorDetails) : base($"{errorDetails.Service} external service error occurred > {errorDetails.StatusCode} > {errorDetails.Details}")
    {
        ErrorDetails = errorDetails;
    }

    public ExternalServiceErrorDetails ErrorDetails { get; }
}
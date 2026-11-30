namespace Egma.Template.Api.Middlewares.Exceptions;

[ExcludeFromCodeCoverage]
public class ExternalServiceErrorDetails
{
    public int StatusCode { get; set; }
    public string Origin { get; set; } = default!;
    public string Service { get; set; } = default!;
    public string? Details { get; set; } = default!;
    public string? Type { get; set; } = default!;
    public string? Id { get; set; }
    public string? Code { get; set; }
    public bool ServiceUnavailable => StatusCode is 502 or 503 or 504;
}
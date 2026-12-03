using Egma.Technical.Observability;
using Egma.Technical.Observability.Configurations;
using Xunit;

namespace Egma.Technical.Tests.Observability;

public sealed class ObservabilityResourceTests
{
    [Theory]
    [InlineData("", "http://collector:4317", "logs", "http://collector:4317/")]
    [InlineData("grpc", "http://collector:4317", "traces", "http://collector:4317/")]
    [InlineData("http/protobuf", "http://collector:4318", "logs", "http://collector:4318/v1/logs")]
    [InlineData("HttpProtobuf", "http://collector:4318/otlp/", "metrics", "http://collector:4318/otlp/v1/metrics")]
    public void GetSignalEndpoint_AppendsSignalPathOnlyForHttpProtobuf(string protocol, string collectorUri, string signal, string expected)
    {
        var configuration = new ObservabilityConfiguration { Protocol = protocol };

        var endpoint = ObservabilityResource.GetSignalEndpoint(new Uri(collectorUri), configuration, signal);

        Assert.Equal(expected, endpoint.ToString());
    }
}

using Egma.Technical.Extensions;
using Microsoft.Extensions.Hosting;

namespace Egma.Technical.Tests.Extensions;

public class HostEnvironmentExtensionTests
{
    [Theory]
    [InlineData("Localhost", true)]
    [InlineData("localhost", true)]
    [InlineData("Development", false)]
    public void IsLocalhostDevelopment_MatchesEnvironmentIgnoringCase(string name, bool expected)
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(name);
        Assert.Equal(expected, environment.IsLocalhostDevelopment());
    }
}

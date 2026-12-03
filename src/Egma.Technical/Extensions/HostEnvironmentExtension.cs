using Microsoft.Extensions.Hosting;

namespace Egma.Technical.Extensions;

public static class HostEnvironmentExtension
{
    private const string LocalDevelopmentEnvironmentName = "Localhost";

    public static bool IsLocalhostDevelopment(this IHostEnvironment hostEnvironment)
    {
        return hostEnvironment.EnvironmentName.Equals(LocalDevelopmentEnvironmentName, StringComparison.OrdinalIgnoreCase);
    }
}

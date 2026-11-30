namespace Egma.Template.Api.Extensions;

[ExcludeFromCodeCoverage]
internal static class HostEnvironmentExtension
{
    private const string LocalDevelopmentEnvironmentName = "Localhost";
    internal static bool IsLocalhostDevelopment(this IHostEnvironment hostEnvironment)
    {
        return hostEnvironment.EnvironmentName.Equals(LocalDevelopmentEnvironmentName, StringComparison.OrdinalIgnoreCase);
    }
}
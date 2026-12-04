using System.Text.Json;
using System.Diagnostics;
using System.Reflection;
using System.Runtime;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Egma.Technical.Health;

public static class DetailedHealthCheckResponseWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    public static Task WriteAsync(HttpContext context, HealthReport report)
    {
        var environment = context.RequestServices.GetRequiredService<IHostEnvironment>();
        var applicationAssembly = AppDomain.CurrentDomain.GetAssemblies()
            .FirstOrDefault(assembly => assembly.GetName().Name == environment.ApplicationName);
        using var process = Process.GetCurrentProcess();
        var gcInfo = GC.GetGCMemoryInfo();
        context.Response.ContentType = "application/json; charset=utf-8";
        context.Response.Headers.CacheControl = "no-store";

        var response = new
        {
            status = report.Status.ToString(),
            timestampUtc = DateTimeOffset.UtcNow,
            application = new
            {
                name = environment.ApplicationName,
                environment = environment.EnvironmentName,
                version = applicationAssembly?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                    ?? applicationAssembly?.GetName().Version?.ToString()
            },
            dotnet = new
            {
                buildSdkVersion = applicationAssembly?.GetCustomAttributes<AssemblyMetadataAttribute>()
                    .SingleOrDefault(attribute => attribute.Key == "DotNetSdkVersion")?.Value,
                runtimeVersion = Environment.Version.ToString(),
                frameworkDescription = RuntimeInformation.FrameworkDescription
            },
            memory = new
            {
                workingSetMegabytes = ToMegabytes(process.WorkingSet64),
                privateMemoryMegabytes = ToMegabytes(process.PrivateMemorySize64),
                managedUsedMegabytes = ToMegabytes(GC.GetTotalMemory(forceFullCollection: false)),
                totalAllocatedMegabytes = ToMegabytes(GC.GetTotalAllocatedBytes(precise: false)),
                gc = new
                {
                    isServerGc = GCSettings.IsServerGC,
                    latencyMode = GCSettings.LatencyMode.ToString(),
                    collectionCounts = new
                    {
                        gen0 = GC.CollectionCount(0),
                        gen1 = GC.CollectionCount(1),
                        gen2 = GC.CollectionCount(2)
                    },
                    lastCollection = gcInfo.Index == 0 ? null : new
                    {
                        index = gcInfo.Index,
                        generation = gcInfo.Generation,
                        heapSizeMegabytes = ToMegabytes(gcInfo.HeapSizeBytes),
                        fragmentedMegabytes = ToMegabytes(gcInfo.FragmentedBytes),
                        totalCommittedMegabytes = ToMegabytes(gcInfo.TotalCommittedBytes),
                        memoryLoadMegabytes = ToMegabytes(gcInfo.MemoryLoadBytes),
                        highMemoryLoadThresholdMegabytes = ToMegabytes(gcInfo.HighMemoryLoadThresholdBytes),
                        totalAvailableMemoryMegabytes = ToMegabytes(gcInfo.TotalAvailableMemoryBytes),
                        pauseTimePercentage = gcInfo.PauseTimePercentage
                    }
                }
            },
            summary = new
            {
                total = report.Entries.Count,
                healthy = report.Entries.Count(entry => entry.Value.Status == HealthStatus.Healthy),
                degraded = report.Entries.Count(entry => entry.Value.Status == HealthStatus.Degraded),
                unhealthy = report.Entries.Count(entry => entry.Value.Status == HealthStatus.Unhealthy)
            },
            totalDurationMilliseconds = report.TotalDuration.TotalMilliseconds,
            checks = report.Entries
                .OrderBy(entry => entry.Key, StringComparer.Ordinal)
                .Select(entry => new
                {
                    name = entry.Key,
                    status = entry.Value.Status.ToString(),
                    description = entry.Value.Exception is null ? entry.Value.Description : SafeErrorMessage(entry.Value.Exception),
                    durationMilliseconds = entry.Value.Duration.TotalMilliseconds,
                    exceptionType = entry.Value.Exception?.GetType().Name,
                    error = entry.Value.Exception is { } exception ? SafeErrorMessage(exception) : null,
                    tags = entry.Value.Tags.OrderBy(tag => tag, StringComparer.Ordinal),
                    data = entry.Value.Data.ToDictionary(
                        pair => pair.Key,
                        pair => IsSensitiveKey(pair.Key) ? "[REDACTED]"
                            : pair.Key == "query" && pair.Value is "SELECT 1" ? pair.Value
                            : SafeDataValue(pair.Value))
                })
        };

        return JsonSerializer.SerializeAsync(
            context.Response.Body,
            response,
            JsonOptions,
            context.RequestAborted);
    }

    internal static double ToMegabytes(long bytes) => Math.Round(bytes / 1_000_000d, 2);

    private static string SafeErrorMessage(Exception exception) => exception switch
    {
        TimeoutException => "The dependency did not respond within the allotted time.",
        OperationCanceledException => "The dependency check was canceled.",
        _ => "The dependency check failed. Consult the application logs for diagnostic details."
    };

    private static bool IsSensitiveKey(string key)
        => new[] { "password", "secret", "token", "credential", "connectionstring", "apikey", "authorization" }
            .Any(part => key.Contains(part, StringComparison.OrdinalIgnoreCase));

    private static object? SafeDataValue(object? value) => value switch
    {
        null => null,
        bool or byte or sbyte or short or ushort or int or uint or long or ulong or decimal => value,
        double number when double.IsFinite(number) => number,
        float number when float.IsFinite(number) => number,
        TimeSpan duration => duration.TotalMilliseconds,
        HealthStatus status => status.ToString(),
        _ => "[REDACTED]"
    };
}

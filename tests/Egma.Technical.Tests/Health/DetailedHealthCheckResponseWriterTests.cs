using System.Text.Json;
using Egma.Technical.Health;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Egma.Technical.Tests.Health;

public class DetailedHealthCheckResponseWriterTests
{
    [Fact]
    public async Task WriteAsync_IncludesSummaryMetadataAndSafeDiagnostics()
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns("Staging");
        environment.ApplicationName.Returns(typeof(DetailedHealthCheckResponseWriterTests).Assembly.GetName().Name!);
        using var services = new ServiceCollection().AddSingleton(environment).BuildServiceProvider();
        await using var body = new MemoryStream();
        var context = new DefaultHttpContext { RequestServices = services };
        context.Response.Body = body;
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        var report = new HealthReport(new Dictionary<string, HealthReportEntry>
        {
            ["database"] = new(HealthStatus.Unhealthy, "Password=private-value",
                TimeSpan.FromMilliseconds(20), new TimeoutException("Password=private-value"),
                new Dictionary<string, object>
                {
                    ["retryCount"] = 2,
                    ["query"] = "SELECT 1",
                    ["apiToken"] = 123456,
                    ["connection"] = "Password=private-value",
                    ["nested"] = new { Password = "private-value" }
                }, ["ready"]),
            ["redis"] = new(HealthStatus.Degraded, "Slow", TimeSpan.FromMilliseconds(10), null, null),
            ["rabbitmq"] = new(HealthStatus.Healthy, "Ready", TimeSpan.FromMilliseconds(1), null, null)
        }, TimeSpan.FromMilliseconds(21));

        var before = DateTimeOffset.UtcNow;
        await DetailedHealthCheckResponseWriter.WriteAsync(context, report);
        body.Position = 0;
        using var json = await JsonDocument.ParseAsync(body);
        var root = json.RootElement;

        Assert.Equal("Unhealthy", root.GetProperty("status").GetString());
        Assert.InRange(root.GetProperty("timestampUtc").GetDateTimeOffset(), before, DateTimeOffset.UtcNow);
        Assert.Equal(environment.ApplicationName, root.GetProperty("application").GetProperty("name").GetString());
        Assert.Equal("Staging", root.GetProperty("application").GetProperty("environment").GetString());
        Assert.NotEmpty(root.GetProperty("application").GetProperty("version").GetString()!);
        var dotnet = root.GetProperty("dotnet");
        Assert.True(Version.TryParse(dotnet.GetProperty("buildSdkVersion").GetString(), out _));
        Assert.Equal(Environment.Version.ToString(), dotnet.GetProperty("runtimeVersion").GetString());
        Assert.Equal(System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription,
            dotnet.GetProperty("frameworkDescription").GetString());
        var memory = root.GetProperty("memory");
        Assert.True(memory.GetProperty("workingSetMegabytes").GetDouble() > 0);
        Assert.True(memory.GetProperty("privateMemoryMegabytes").GetDouble() >= 0);
        Assert.True(memory.GetProperty("managedUsedMegabytes").GetDouble() > 0);
        Assert.True(memory.GetProperty("totalAllocatedMegabytes").GetDouble() > 0);
        var gc = memory.GetProperty("gc");
        Assert.Equal(System.Runtime.GCSettings.IsServerGC, gc.GetProperty("isServerGc").GetBoolean());
        Assert.NotEmpty(gc.GetProperty("latencyMode").GetString()!);
        foreach (var generation in new[] { "gen0", "gen1", "gen2" })
            Assert.True(gc.GetProperty("collectionCounts").GetProperty(generation).GetInt32() >= 0);
        var lastCollection = gc.GetProperty("lastCollection");
        if (lastCollection.ValueKind != JsonValueKind.Null)
        {
            Assert.True(lastCollection.GetProperty("index").GetInt64() > 0);
            Assert.True(lastCollection.GetProperty("heapSizeMegabytes").GetDouble() >= 0);
            Assert.True(lastCollection.GetProperty("fragmentedMegabytes").GetDouble() >= 0);
        }
        var summary = root.GetProperty("summary");
        Assert.Equal(3, summary.GetProperty("total").GetInt32());
        Assert.Equal(1, summary.GetProperty("healthy").GetInt32());
        Assert.Equal(1, summary.GetProperty("degraded").GetInt32());
        Assert.Equal(1, summary.GetProperty("unhealthy").GetInt32());
        var database = root.GetProperty("checks")[0];
        Assert.Equal("ready", database.GetProperty("tags")[0].GetString());
        Assert.Equal(2, database.GetProperty("data").GetProperty("retryCount").GetInt32());
        Assert.Equal("SELECT 1", database.GetProperty("data").GetProperty("query").GetString());
        Assert.Equal("[REDACTED]", database.GetProperty("data").GetProperty("apiToken").GetString());
        Assert.Equal("[REDACTED]", database.GetProperty("data").GetProperty("connection").GetString());
        Assert.Equal("[REDACTED]", database.GetProperty("data").GetProperty("nested").GetString());
        Assert.Contains("allotted time", database.GetProperty("error").GetString());
        Assert.DoesNotContain("private-value", root.GetRawText());
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, context.Response.StatusCode);
    }

    [Theory]
    [InlineData(0L, 0d)]
    [InlineData(1_000_000L, 1d)]
    [InlineData(294_305_792L, 294.31d)]
    public void ToMegabytes_ConvertsBytesAndRounds(long bytes, double expected)
        => Assert.Equal(expected, DetailedHealthCheckResponseWriter.ToMegabytes(bytes));
}

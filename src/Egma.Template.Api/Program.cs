using Serilog;
using Serilog.Formatting.Json;
using Egma.Template.Api;

const string corsPolicyName = nameof(corsPolicyName);

// Same JSON format as the configured console sink, so startup failures are parsed like any other log.
Log.Logger = new LoggerConfiguration()
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Application", "Egma.Template.Api")
    .WriteTo.Console(new JsonFormatter())
    .CreateBootstrapLogger();

try
{
    Log.Information("Starting Egma.Template.Api host");

    var builder = WebApplication.CreateBuilder(args);
    builder.AddApi(corsPolicyName);

    var app = builder.Build();
    app.UseApi(corsPolicyName);

    await app.RunAsync();
}
catch (Exception e) when (e is not HostAbortedException)
{
    Log.Fatal(e, "An unhandled exception occurred - host terminated unexpectedly");
    Environment.ExitCode = 1;
}
finally
{
    await Log.CloseAndFlushAsync();
    Log.Information("Host shutdown complete");
}

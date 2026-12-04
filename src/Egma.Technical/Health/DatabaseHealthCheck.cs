using System.Data;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Egma.Technical.Health;

public sealed class DatabaseHealthCheck<TContext>(TContext dbContext) : IHealthCheck
    where TContext : DbContext
{
    internal const string Query = "SELECT 1";

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var data = new Dictionary<string, object> { ["query"] = Query, ["queryAttempted"] = false };
        long? queryStarted = null;
        var opened = false;
        try
        {
            if (dbContext.Database.GetDbConnection().State != ConnectionState.Open)
            {
                await dbContext.Database.OpenConnectionAsync(cancellationToken);
                opened = true;
            }

            await using var command = dbContext.Database.GetDbConnection().CreateCommand();
            command.CommandText = Query;
            command.CommandTimeout = dbContext.Database.GetCommandTimeout() ?? 30;
            queryStarted = Stopwatch.GetTimestamp();
            data["queryAttempted"] = true;
            var result = await command.ExecuteScalarAsync(cancellationToken);
            data["queryDurationMilliseconds"] = Stopwatch.GetElapsedTime(queryStarted.Value).TotalMilliseconds;

            if (result is int number)
                data["result"] = number;

            return result is 1
                ? HealthCheckResult.Healthy("Database probe succeeded.", data)
                : new HealthCheckResult(context.Registration.FailureStatus,
                    "Database probe returned an unexpected result.", data: data);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            if (queryStarted is { } started)
                data["queryDurationMilliseconds"] = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            return new HealthCheckResult(context.Registration.FailureStatus,
                "Database probe failed.", exception, data);
        }
        finally
        {
            if (opened)
                await dbContext.Database.CloseConnectionAsync();
        }
    }
}

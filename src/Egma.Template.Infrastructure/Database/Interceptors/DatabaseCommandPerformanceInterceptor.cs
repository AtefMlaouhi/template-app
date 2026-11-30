using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Egma.Template.Infrastructure.Database.Interceptors;

/// <summary>
/// Logs failed database commands (always with the SQL text, to diagnose the error) and slow successful commands
/// (SQL text only in local/dev environments, as it may contain sensitive data).
/// </summary>
internal sealed partial class DatabaseCommandPerformanceInterceptor(
    ILogger<DatabaseCommandPerformanceInterceptor> logger,
    IHostEnvironment environment) : DbCommandInterceptor
{
    private const string LocalhostEnvironmentName = "Localhost";
    private static readonly TimeSpan WarningThreshold = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan ErrorThreshold = TimeSpan.FromSeconds(5);

    private readonly bool _logSlowCommandText = environment.IsDevelopment() || environment.IsEnvironment(LocalhostEnvironmentName);

    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    {
        LogDuration(command, eventData.Duration);
        return base.NonQueryExecuted(command, eventData, result);
    }

    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        LogDuration(command, eventData.Duration);
        return base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
    {
        LogDuration(command, eventData.Duration);
        return base.ReaderExecuted(command, eventData, result);
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        LogDuration(command, eventData.Duration);
        return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override object? ScalarExecuted(DbCommand command, CommandExecutedEventData eventData, object? result)
    {
        LogDuration(command, eventData.Duration);
        return base.ScalarExecuted(command, eventData, result);
    }

    public override ValueTask<object?> ScalarExecutedAsync(DbCommand command, CommandExecutedEventData eventData, object? result, CancellationToken cancellationToken = default)
    {
        LogDuration(command, eventData.Duration);
        return base.ScalarExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override void CommandFailed(DbCommand command, CommandErrorEventData eventData)
    {
        LogFailure(command, eventData.Duration, eventData.Exception);
        base.CommandFailed(command, eventData);
    }

    public override Task CommandFailedAsync(DbCommand command, CommandErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        LogFailure(command, eventData.Duration, eventData.Exception);
        return base.CommandFailedAsync(command, eventData, cancellationToken);
    }

    internal void LogFailure(DbCommand command, TimeSpan duration, Exception exception) =>
        LogCommandFailed(logger, exception, duration.TotalMilliseconds, command.CommandType, command.CommandText);

    internal void LogDuration(DbCommand command, TimeSpan duration)
    {
        if (duration < WarningThreshold)
        {
            return;
        }

        var durationMilliseconds = duration.TotalMilliseconds;
        var commandText = _logSlowCommandText ? command.CommandText : null;
        if (duration >= ErrorThreshold)
        {
            LogErrorThresholdExceeded(logger, durationMilliseconds, command.CommandType, commandText);
            return;
        }

        LogWarningThresholdExceeded(logger, durationMilliseconds, command.CommandType, commandText);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Database command failed. Duration: {DurationMilliseconds} ms, CommandType: {CommandType}, Command: {CommandText}")]
    private static partial void LogCommandFailed(ILogger logger, Exception exception, double durationMilliseconds, System.Data.CommandType commandType, string commandText);

    [LoggerMessage(Level = LogLevel.Error, Message = "Database command exceeded the error threshold. Duration: {DurationMilliseconds} ms, CommandType: {CommandType}, Command: {CommandText}")]
    private static partial void LogErrorThresholdExceeded(ILogger logger, double durationMilliseconds, System.Data.CommandType commandType, string? commandText);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Database command exceeded the warning threshold. Duration: {DurationMilliseconds} ms, CommandType: {CommandType}, Command: {CommandText}")]
    private static partial void LogWarningThresholdExceeded(ILogger logger, double durationMilliseconds, System.Data.CommandType commandType, string? commandText);
}

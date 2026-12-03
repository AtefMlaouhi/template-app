using Egma.Technical.Database.Interceptors;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Egma.Technical.Tests.Database.Interceptors;

public class DatabaseCommandPerformanceInterceptorTests
{
    private const string Sql = "SELECT * FROM Quotes WHERE Secret = 'x'";
    private readonly CapturingLogger _logger = new();

    [Theory]
    [InlineData("Prod", null)]
    [InlineData("Uat", null)]
    [InlineData("Development", Sql)]
    [InlineData("Localhost", Sql)]
    public void SlowCommand_LogsCommandTextOnlyInLocalEnvironments(string environmentName, string? expectedCommandText)
    {
        var interceptor = CreateInterceptor(environmentName);

        interceptor.LogDuration(new SqlCommand(Sql), TimeSpan.FromMilliseconds(300));

        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(expectedCommandText, entry.Properties["CommandText"]);
        Assert.Equal(300d, entry.Properties["DurationMilliseconds"]);
    }

    [Fact]
    public void FastCommand_IsNotLogged()
    {
        CreateInterceptor("Prod").LogDuration(new SqlCommand(Sql), TimeSpan.FromMilliseconds(50));

        Assert.Empty(_logger.Entries);
    }

    [Theory]
    [InlineData("Prod")]
    [InlineData("Development")]
    public void FailedCommand_IsAlwaysLoggedAsErrorWithCommandTextAndException(string environmentName)
    {
        var exception = new InvalidOperationException("deadlock");

        CreateInterceptor(environmentName).LogFailure(new SqlCommand(Sql), TimeSpan.FromMilliseconds(5), exception);

        var entry = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal(Sql, entry.Properties["CommandText"]);
        Assert.Same(exception, entry.Exception);
    }

    [Fact]
    public async Task InterceptorCallbacks_PreserveResultsAndLogCommandDurationAndFailures()
    {
        var interceptor = CreateInterceptor("Development");
        using var connection = new SqlConnection();
        using var command = new SqlCommand(Sql, connection);
        var reader = Substitute.For<DbDataReader>();
        var duration = TimeSpan.FromSeconds(6);
        var completed = new CommandExecutedEventData(null!, (_, _) => "", connection, command, "id", null,
            DbCommandMethod.ExecuteNonQuery, Guid.NewGuid(), Guid.NewGuid(), null, false, false,
            DateTimeOffset.UtcNow, duration, CommandSource.Unknown);
        var failure = new InvalidOperationException("failed");
        var failed = new CommandErrorEventData(null!, (_, _) => "", connection, command, "id", null,
            DbCommandMethod.ExecuteNonQuery, Guid.NewGuid(), Guid.NewGuid(), failure, false, false,
            DateTimeOffset.UtcNow, duration, CommandSource.Unknown);

        Assert.Equal(2, interceptor.NonQueryExecuted(command, completed, 2));
        Assert.Equal(3, await interceptor.NonQueryExecutedAsync(command, completed, 3));
        Assert.Same(reader, interceptor.ReaderExecuted(command, completed, reader));
        Assert.Same(reader, await interceptor.ReaderExecutedAsync(command, completed, reader));
        Assert.Equal(4, interceptor.ScalarExecuted(command, completed, 4));
        Assert.Equal(5, await interceptor.ScalarExecutedAsync(command, completed, 5));
        interceptor.CommandFailed(command, failed);
        await interceptor.CommandFailedAsync(command, failed);

        Assert.Equal(8, _logger.Entries.Count);
        Assert.All(_logger.Entries, entry => Assert.Equal(LogLevel.Error, entry.Level));
        Assert.All(_logger.Entries.Take(6), entry => Assert.Equal(Sql, entry.Properties["CommandText"]));
        Assert.Same(failure, _logger.Entries[^1].Exception);
    }

    private DatabaseCommandPerformanceInterceptor CreateInterceptor(string environmentName)
    {
        var environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);
        return new DatabaseCommandPerformanceInterceptor(_logger, environment);
    }

    private sealed record LogEntry(LogLevel Level, IReadOnlyDictionary<string, object?> Properties, Exception? Exception);

    private sealed class CapturingLogger : ILogger<DatabaseCommandPerformanceInterceptor>
    {
        public List<LogEntry> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var properties = state as IEnumerable<KeyValuePair<string, object?>> ?? [];
            Entries.Add(new LogEntry(logLevel, properties.ToDictionary(pair => pair.Key, pair => pair.Value), exception));
        }
    }
}

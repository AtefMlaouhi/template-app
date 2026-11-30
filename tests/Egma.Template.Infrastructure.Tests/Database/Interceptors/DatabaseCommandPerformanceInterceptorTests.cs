using Egma.Template.Infrastructure.Database.Interceptors;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace Egma.Template.Infrastructure.Tests.Database.Interceptors;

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

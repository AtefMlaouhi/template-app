namespace Egma.Template.Application.Tests.Abstractions.Behaviors;

using Application.Abstractions.Behaviors;
using ErrorOr;
using MediatR;
using Microsoft.Extensions.Logging;

public class LoggingBehaviorTest
{
    private readonly CapturingLogger _logger = new();

    [Fact]
    public async Task Handle_WhenSuccessful_LogsExecutingAtDebugAndSuccessWithElapsedTime()
    {
        var behavior = new LoggingBehavior<LoggingTestRequest, ErrorOr<int>>(_logger);

        await behavior.Handle(new LoggingTestRequest(), _ => Task.FromResult<ErrorOr<int>>(42), CancellationToken.None);

        _logger.Entries.Select(entry => (entry.Level, entry.EventId)).Should().Equal(
            (LogLevel.Debug, 9001),
            (LogLevel.Information, 9002));
        _logger.Entries[1].Properties.Should().ContainKey("ElapsedMilliseconds");
    }

    [Fact]
    public async Task Handle_WhenResultIsError_LogsWarningWithElapsedTime()
    {
        var behavior = new LoggingBehavior<LoggingTestRequest, ErrorOr<int>>(_logger);

        await behavior.Handle(new LoggingTestRequest(), _ => Task.FromResult<ErrorOr<int>>(Error.Conflict()), CancellationToken.None);

        var failure = _logger.Entries.Single(entry => entry.EventId == 9003);
        failure.Level.Should().Be(LogLevel.Warning);
        failure.Properties.Should().ContainKey("ElapsedMilliseconds");
    }

    [Fact]
    public async Task Handle_WhenNextThrows_LogsAtDebugWithoutExceptionAndRethrows()
    {
        var behavior = new LoggingBehavior<LoggingTestRequest, ErrorOr<int>>(_logger);

        var act = () => behavior.Handle(new LoggingTestRequest(), _ => throw new InvalidOperationException("boom"), CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>();
        var exceptionEntry = _logger.Entries.Single(entry => entry.EventId == 9004);
        exceptionEntry.Level.Should().Be(LogLevel.Debug);
        exceptionEntry.Exception.Should().BeNull();
        exceptionEntry.Properties["ExceptionType"].Should().Be(nameof(InvalidOperationException));
    }

    public sealed record LoggingTestRequest : IRequest<ErrorOr<int>>;

    private sealed record LogEntry(LogLevel Level, int EventId, IReadOnlyDictionary<string, object?> Properties, Exception? Exception);

    private sealed class CapturingLogger : ILogger<LoggingBehavior<LoggingTestRequest, ErrorOr<int>>>
    {
        public List<LogEntry> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var properties = state as IEnumerable<KeyValuePair<string, object?>> ?? [];
            Entries.Add(new LogEntry(logLevel, eventId.Id, properties.ToDictionary(pair => pair.Key, pair => pair.Value), exception));
        }
    }
}

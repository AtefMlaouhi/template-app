namespace Egma.Technical.Tests;

using Microsoft.Extensions.Logging;
using Xunit.Abstractions;

/// <summary>
/// Logger implementation for XUnit tests.
/// </summary>
public class XUnitLogger<T> : ILogger<T>
{
    private readonly ITestOutputHelper? _output;

    public XUnitLogger(ITestOutputHelper? output = null)
    {
        _output = output;
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
    {
        return null;
    }

    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var message = formatter(state, exception);
        
        try
        {
            _output?.WriteLine($"[{logLevel}] {message}");
            if (exception != null)
            {
                _output?.WriteLine(exception.ToString());
            }
        }
        catch
        {
            // Ignore output failures in tests
        }
    }
}

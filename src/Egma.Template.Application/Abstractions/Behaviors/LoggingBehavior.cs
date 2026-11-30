using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Serilog.Context;

namespace Egma.Template.Application.Abstractions.Behaviors;

public partial class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger) : IPipelineBehavior<TRequest, TResponse>
  where TRequest : IBaseRequest
  where TResponse : IErrorOr
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(next);

        var name = request.GetType().Name;
        var startTimestamp = Stopwatch.GetTimestamp();
        LogExecuting(logger, name);
        try
        {
            var result = await next(cancellationToken);
            var elapsedMilliseconds = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;
            result.Switch(
                () => LogSucceeded(logger, name, elapsedMilliseconds),
                errors =>
                {
                    using (LogContext.PushProperty("Error(s)", errors, true))
                    {
                        LogFailed(logger, name, elapsedMilliseconds);
                    }
                });

            return result;
        }
        catch (Exception exception)
        {
            LogException(logger, name, exception.GetType().Name, Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds);
            throw;
        }
    }

    [LoggerMessage(EventId = 9001, Level = LogLevel.Debug, Message = "Executing request {Request}")]
    private static partial void LogExecuting(ILogger logger, string request);

    [LoggerMessage(EventId = 9002, Level = LogLevel.Information, Message = "Request {Request} executed with success in {ElapsedMilliseconds} ms")]
    private static partial void LogSucceeded(ILogger logger, string request, double elapsedMilliseconds);

    [LoggerMessage(EventId = 9003, Level = LogLevel.Warning, Message = "Request {Request} did not execute successfully in {ElapsedMilliseconds} ms")]
    private static partial void LogFailed(ILogger logger, string request, double elapsedMilliseconds);

    [LoggerMessage(EventId = 9004, Level = LogLevel.Debug, Message = "Request {Request} raised {ExceptionType} after {ElapsedMilliseconds} ms")]
    private static partial void LogException(ILogger logger, string request, string exceptionType, double elapsedMilliseconds);
}

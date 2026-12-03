using Egma.Technical.Correlation;
using Hangfire;
using Hangfire.Client;
using Hangfire.Common;
using Hangfire.Server;
using Hangfire.States;
using Hangfire.Storage;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Egma.Technical.Tests.Correlation;

public class CorrelationJobFilterTests
{
    private readonly CorrelationJobFilter _filter = new();
    private readonly JobStorage _storage = Substitute.For<JobStorage>();
    private readonly IStorageConnection _connection = Substitute.For<IStorageConnection>();

    [Fact]
    public void OnCreating_StoresCurrentCorrelationIdAsJobParameter()
    {
        var context = new CreatingContext(new CreateContext(_storage, _connection, Job.FromExpression(() => SampleJob.Run()), new EnqueuedState()));

        using (CorrelationContext.Begin("corr-1"))
        {
            _filter.OnCreating(context);
        }

        Assert.Equal("corr-1", context.Parameters["CorrelationId"]);
    }

    [Fact]
    public void OnCreating_WithoutCorrelation_DoesNotStoreParameter()
    {
        var context = new CreatingContext(new CreateContext(_storage, _connection, Job.FromExpression(() => SampleJob.Run()), new EnqueuedState()));

        _filter.OnCreating(context);

        Assert.False(context.Parameters.ContainsKey("CorrelationId"));
    }

    [Fact]
    public void OnCreated_DoesNotModifyCreatedContext()
    {
        var createContext = new CreateContext(_storage, _connection, Job.FromExpression(() => SampleJob.Run()), new EnqueuedState());
        var context = new CreatedContext(
            createContext,
            new BackgroundJob("job-42", Job.FromExpression(() => SampleJob.Run()), DateTime.UtcNow),
            false,
            null)
        {
            ExceptionHandled = true
        };

        _filter.OnCreated(context);

        Assert.True(context.ExceptionHandled);
    }

    [Theory]
    [InlineData("\"corr-1\"", "corr-1")]
    [InlineData(null, "job-42")]
    [InlineData("\"   \"", "job-42")]
    public void Performing_RestoresCorrelationId_OrFallsBackToJobId_UntilPerformed(string? storedParameter, string expected)
    {
        _connection.GetJobParameter("job-42", "CorrelationId").Returns(storedParameter);
        var performContext = new PerformContext(_storage, _connection,
            new BackgroundJob("job-42", Job.FromExpression(() => SampleJob.Run()), DateTime.UtcNow), new JobCancellationToken(false));

        _filter.OnPerforming(new PerformingContext(performContext));
        var duringJob = CorrelationContext.Current;
        _filter.OnPerformed(new PerformedContext(performContext, null, false, null));

        Assert.Equal(expected, duringJob);
        Assert.Null(CorrelationContext.Current);
    }

    [Fact]
    public void FilterCallbacks_RejectNullContexts()
    {
        Assert.Throws<ArgumentNullException>("context", () => _filter.OnCreating(null!));
        Assert.Throws<ArgumentNullException>("context", () => _filter.OnPerforming(null!));
        Assert.Throws<ArgumentNullException>("context", () => _filter.OnPerformed(null!));
    }

    [Fact]
    public void OnPerformed_WithoutAnActiveJobScope_LeavesCorrelationUnchanged()
    {
        var context = new PerformContext(_storage, _connection,
            new BackgroundJob("job-42", Job.FromExpression(() => SampleJob.Run()), DateTime.UtcNow), new JobCancellationToken(false));
        using var outer = CorrelationContext.Begin("outer");

        _filter.OnPerformed(new PerformedContext(context, null, false, null));

        Assert.Equal("outer", CorrelationContext.Current);
    }

    [Fact]
    public void Performed_RestoresOuterCorrelationAndRemovesJobLogPropertiesAfterFailure()
    {
        _connection.GetJobParameter("job-42", "CorrelationId").Returns("\"job-correlation\"");
        var context = new PerformContext(_storage, _connection,
            new BackgroundJob("job-42", Job.FromExpression(() => SampleJob.Run()), DateTime.UtcNow), new JobCancellationToken(false));
        var sink = new CapturingSink();
        using var logger = new LoggerConfiguration().Enrich.FromLogContext().WriteTo.Sink(sink).CreateLogger();
        using var outer = CorrelationContext.Begin("outer");

        _filter.OnPerforming(new PerformingContext(context));
        Assert.Equal("job-correlation", CorrelationContext.Current);
        logger.Information("During job");
        _filter.OnPerformed(new PerformedContext(context, null, false, new InvalidOperationException("job failed")));
        logger.Information("After job");
        _filter.OnPerformed(new PerformedContext(context, null, false, null));

        Assert.Equal("outer", CorrelationContext.Current);
        Assert.Equal("job-42", Assert.IsType<ScalarValue>(sink.Events[0].Properties["JobId"]).Value);
        Assert.Equal("SampleJob.Run", Assert.IsType<ScalarValue>(sink.Events[0].Properties["JobName"]).Value);
        Assert.False(sink.Events[1].Properties.ContainsKey("JobId"));
        Assert.False(sink.Events[1].Properties.ContainsKey("JobName"));
    }

    private sealed class CapturingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];
        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }

    public static class SampleJob
    {
        public static void Run()
        {
        }
    }
}

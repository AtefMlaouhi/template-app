using Egma.Template.Infrastructure.Correlation;
using Hangfire;
using Hangfire.Client;
using Hangfire.Common;
using Hangfire.Server;
using Hangfire.States;
using Hangfire.Storage;
using NSubstitute;
using Xunit;

namespace Egma.Template.Infrastructure.Tests.Correlation;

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

    [Theory]
    [InlineData("\"corr-1\"", "corr-1")]
    [InlineData(null, "job-42")]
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

    public static class SampleJob
    {
        public static void Run()
        {
        }
    }
}

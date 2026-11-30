using Hangfire.Client;
using Hangfire.Common;
using Hangfire.Server;
using Serilog.Context;

namespace Egma.Template.Infrastructure.Correlation;

/// <summary>
/// Stores the current correlation id as a job parameter when a job is created, and restores it (falling back to the
/// job id for recurring/out-of-request jobs) with <c>JobId</c> and <c>JobName</c> in the log context while the job runs.
/// </summary>
public sealed class CorrelationJobFilter : JobFilterAttribute, IClientFilter, IServerFilter
{
    internal const string CorrelationIdParameter = "CorrelationId";
    private const string ScopeItemKey = "Egma.Template.CorrelationScope";

    public void OnCreating(CreatingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (CorrelationContext.Current is { } correlationId)
        {
            context.SetJobParameter(CorrelationIdParameter, correlationId);
        }
    }

    public void OnCreated(CreatedContext context)
    {
    }

    public void OnPerforming(PerformingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var jobId = context.BackgroundJob.Id;
        var correlationId = context.GetJobParameter<string>(CorrelationIdParameter);

        context.Items[ScopeItemKey] = new CompositeDisposable(
            CorrelationContext.Begin(string.IsNullOrWhiteSpace(correlationId) ? jobId : correlationId),
            LogContext.PushProperty("JobId", jobId),
            LogContext.PushProperty("JobName", $"{context.BackgroundJob.Job.Type.Name}.{context.BackgroundJob.Job.Method.Name}"));
    }

    public void OnPerformed(PerformedContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Items.Remove(ScopeItemKey, out var scope) && scope is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }

    private sealed class CompositeDisposable(params IDisposable[] disposables) : IDisposable
    {
        public void Dispose()
        {
            for (var i = disposables.Length - 1; i >= 0; i--)
            {
                disposables[i].Dispose();
            }
        }
    }
}

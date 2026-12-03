using Egma.Technical.Correlation;

namespace Egma.Technical.Tests.Correlation;

public class CorrelationContextTests
{
    [Fact]
    public async Task NestedScopes_RestorePreviousIdAcrossAwaits()
    {
        Assert.Null(CorrelationContext.Current);
        using (CorrelationContext.Begin("outer"))
        {
            await Task.Yield();
            Assert.Equal("outer", CorrelationContext.Current);
            using (CorrelationContext.Begin("inner"))
            {
                await Task.Yield();
                Assert.Equal("inner", CorrelationContext.Current);
            }
            Assert.Equal("outer", CorrelationContext.Current);
        }
        Assert.Null(CorrelationContext.Current);
    }

    [Fact]
    public async Task ParallelScopes_DoNotLeakBetweenAsyncFlows()
    {
        using var outer = CorrelationContext.Begin("parent");
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var child = Task.Run(async () =>
        {
            using var scope = CorrelationContext.Begin("child");
            ready.SetResult();
            await release.Task;
            return CorrelationContext.Current;
        });

        await ready.Task;
        Assert.Equal("parent", CorrelationContext.Current);
        release.SetResult();
        Assert.Equal("child", await child);
        Assert.Equal("parent", CorrelationContext.Current);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Begin_RejectsMissingCorrelationIds(string? id)
    {
        Assert.ThrowsAny<ArgumentException>(() => CorrelationContext.Begin(id!));
    }

    [Fact]
    public void Dispose_IsIdempotent()
    {
        using var outer = CorrelationContext.Begin("outer");
        var inner = CorrelationContext.Begin("inner");
        inner.Dispose();
        inner.Dispose();
        Assert.Equal("outer", CorrelationContext.Current);
    }
}

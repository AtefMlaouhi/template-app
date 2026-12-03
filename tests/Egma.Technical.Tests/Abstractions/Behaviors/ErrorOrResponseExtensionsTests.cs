using Egma.Technical.Abstractions.Behaviors;
using ErrorOr;

namespace Egma.Technical.Tests.Abstractions.Behaviors;

public class ErrorOrResponseExtensionsTests
{
    [Fact]
    public async Task ThenDoAsync_ExecutesOnlyForSuccess_AndReturnsOriginalResponse()
    {
        ErrorOr<int> success = 42;
        ErrorOr<int> failure = Error.Conflict("conflict", "conflict");
        var calls = 0;
        Task OnSuccess()
        {
            calls++;
            return Task.CompletedTask;
        }

        var successResult = await success.ThenDoAsync(OnSuccess);
        var failureResult = await failure.ThenDoAsync(OnSuccess);

        Assert.Equal(42, successResult.Value);
        Assert.Equal(failure.FirstError, failureResult.FirstError);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task ThenAsync_PropagatesFailure_AndRunsSuccessfulContinuation()
    {
        ErrorOr<int> success = 42;
        ErrorOr<int> failure = Error.Conflict();
        var calls = 0;
        Task<ErrorOr<int>> Next()
        {
            calls++;
            return Task.FromResult<ErrorOr<int>>(100);
        }

        Assert.Equal(100, (await success.ThenAsync(Next)).Value);
        Assert.Equal(failure.FirstError, (await failure.ThenAsync(Next)).FirstError);
        Assert.Equal(1, calls);
    }
}

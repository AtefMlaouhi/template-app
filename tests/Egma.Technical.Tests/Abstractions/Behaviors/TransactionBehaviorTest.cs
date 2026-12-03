namespace Egma.Technical.Tests.Abstractions.Behaviors;

using Egma.Technical.Abstractions.Behaviors;
using Egma.Technical.Abstractions.Messaging.Commands;
using Egma.Technical.Abstractions.Messaging.Queries;
using Egma.Technical.Abstractions.Repositories;
using ErrorOr;
using MediatR;

public class TransactionBehaviorTest
{
    private readonly IUnityOfWork _unitOfWork = Substitute.For<IUnityOfWork>();
    private readonly CommandExecutionContext _context = new();

    public TransactionBehaviorTest()
        => _unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(ErrorOrFactory.From(1));

    [Fact]
    public async Task Handle_WhenCommandSucceeds_CommitsOnceWithRequestToken()
    {
        using var cancellation = new CancellationTokenSource();

        var result = await CommandBehavior().Handle(new TransactionTestCommand(), _ => Task.FromResult<ErrorOr<int>>(42), cancellation.Token);

        result.Value.Should().Be(42);
        await _unitOfWork.Received(1).CommitAsync(cancellation.Token);
    }

    [Fact]
    public async Task Handle_WhenCommandFails_DoesNotCommit()
    {
        var result = await CommandBehavior().Handle(new TransactionTestCommand(), _ => Task.FromResult<ErrorOr<int>>(Error.Conflict()), CancellationToken.None);

        result.FirstError.Type.Should().Be(ErrorType.Conflict);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenRequestIsQuery_DoesNotCommit()
    {
        var behavior = new TransactionBehavior<TransactionTestQuery, ErrorOr<int>>(_unitOfWork, _context);

        var result = await behavior.Handle(new TransactionTestQuery(), _ => Task.FromResult<ErrorOr<int>>(42), CancellationToken.None);

        result.Value.Should().Be(42);
        await _unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenCommitFails_ReturnsCommitErrors()
    {
        var error = Error.Conflict("Database.ConcurrencyConflict");
        _unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns((ErrorOr<int>)error);

        var result = await CommandBehavior().Handle(new TransactionTestCommand(), _ => Task.FromResult<ErrorOr<int>>(42), CancellationToken.None);

        result.Errors.Should().Equal(error);
    }

    [Fact]
    public async Task Handle_WhenHandlerBuildsPostCommitResponse_RebuildsItAfterCommit()
    {
        var generatedValue = 0;
        _unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            generatedValue = 7;
            return ErrorOrFactory.From(1);
        });

        var result = await CommandBehavior().Handle(
            new TransactionTestCommand(),
            _ => Task.FromResult<ErrorOr<int>>(((IPostCommitResponse)_context).Build(() => generatedValue)),
            CancellationToken.None);

        result.Value.Should().Be(7);
    }

    [Fact]
    public async Task Handle_WhenCommandIsSentByAnotherCommand_CommitsOnlyOnce()
    {
        var behavior = CommandBehavior();

        await behavior.Handle(
            new TransactionTestCommand(),
            token => behavior.Handle(new TransactionTestCommand(), _ => Task.FromResult<ErrorOr<int>>(1), token),
            CancellationToken.None);

        await _unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenPostCommitResponseHasWrongType_ThrowsAndResetsContext()
    {
        var behavior = CommandBehavior();
        await Assert.ThrowsAsync<InvalidOperationException>(() => behavior.Handle(
            new TransactionTestCommand(),
            _ =>
            {
                _context.Build(() => "wrong type");
                return Task.FromResult<ErrorOr<int>>(1);
            }, CancellationToken.None));

        var result = await behavior.Handle(new TransactionTestCommand(), _ => Task.FromResult<ErrorOr<int>>(2), CancellationToken.None);
        Assert.Equal(2, result.Value);
        await _unitOfWork.Received(2).CommitAsync(Arg.Any<CancellationToken>());
    }

    private TransactionBehavior<TransactionTestCommand, ErrorOr<int>> CommandBehavior() => new(_unitOfWork, _context);
}

public sealed record TransactionTestCommand : ICommand<int>;

public sealed record TransactionTestQuery : IQuery<int>;

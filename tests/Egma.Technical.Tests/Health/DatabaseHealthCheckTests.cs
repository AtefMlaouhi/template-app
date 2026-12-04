using System.Data;
using System.Data.Common;
using Egma.Technical.Health;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Egma.Technical.Tests.Health;

public class DatabaseHealthCheckTests
{
    [Theory]
    [InlineData(1, HealthStatus.Healthy)]
    [InlineData(0, HealthStatus.Unhealthy)]
    [InlineData(2, HealthStatus.Unhealthy)]
    public async Task CheckHealthAsync_ExecutesProbeAndClosesConnection(int result, HealthStatus expected)
    {
        var command = Substitute.For<DbCommand>();
        command.ExecuteScalarAsync(Arg.Any<CancellationToken>()).Returns((object)result);
        await using var connection = new ProbeConnection(command);
        await using var dbContext = CreateContext(connection);

        var health = await new DatabaseHealthCheck<DbContext>(dbContext).CheckHealthAsync(CreateHealthContext());

        Assert.Equal(expected, health.Status);
        Assert.Equal("SELECT 1", command.CommandText);
        Assert.Equal("SELECT 1", health.Data["query"]);
        Assert.Equal(true, health.Data["queryAttempted"]);
        Assert.Equal(result, health.Data["result"]);
        Assert.True((double)health.Data["queryDurationMilliseconds"] >= 0);
        Assert.Equal(ConnectionState.Closed, connection.State);
        await command.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task CheckHealthAsync_PreservesAlreadyOpenConnection()
    {
        var command = Substitute.For<DbCommand>();
        command.ExecuteScalarAsync(Arg.Any<CancellationToken>()).Returns((object)1);
        await using var connection = new ProbeConnection(command);
        connection.Open();
        await using var dbContext = CreateContext(connection);

        var health = await new DatabaseHealthCheck<DbContext>(dbContext).CheckHealthAsync(CreateHealthContext());

        Assert.Equal(HealthStatus.Healthy, health.Status);
        Assert.Equal(ConnectionState.Open, connection.State);
    }

    [Fact]
    public async Task CheckHealthAsync_ReportsFailureAndClosesConnection()
    {
        var exception = new TimeoutException("Timed out");
        var command = Substitute.For<DbCommand>();
        command.ExecuteScalarAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<object?>(exception));
        await using var connection = new ProbeConnection(command);
        await using var dbContext = CreateContext(connection);

        var health = await new DatabaseHealthCheck<DbContext>(dbContext).CheckHealthAsync(CreateHealthContext());

        Assert.Equal(HealthStatus.Unhealthy, health.Status);
        Assert.Same(exception, health.Exception);
        Assert.Equal(true, health.Data["queryAttempted"]);
        Assert.True((double)health.Data["queryDurationMilliseconds"] >= 0);
        Assert.False(health.Data.ContainsKey("result"));
        Assert.Equal(ConnectionState.Closed, connection.State);
        await command.Received(1).DisposeAsync();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("1")]
    [InlineData(1L)]
    public async Task CheckHealthAsync_RejectsNonIntegerResults(object? result)
    {
        var command = Substitute.For<DbCommand>();
        command.ExecuteScalarAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(result));
        await using var connection = new ProbeConnection(command);
        await using var dbContext = CreateContext(connection);

        var health = await new DatabaseHealthCheck<DbContext>(dbContext)
            .CheckHealthAsync(CreateHealthContext(HealthStatus.Degraded));

        Assert.Equal(HealthStatus.Degraded, health.Status);
        Assert.Equal("Database probe returned an unexpected result.", health.Description);
        Assert.False(health.Data.ContainsKey("result"));
        Assert.Null(health.Exception);
    }

    [Theory]
    [InlineData(null, 30)]
    [InlineData(12, 12)]
    [InlineData(0, 0)]
    public async Task CheckHealthAsync_UsesConfiguredOrDefaultCommandTimeout(int? configured, int expected)
    {
        var command = Substitute.For<DbCommand>();
        command.ExecuteScalarAsync(Arg.Any<CancellationToken>()).Returns((object)1);
        await using var connection = new ProbeConnection(command);
        await using var dbContext = CreateContext(connection);
        dbContext.Database.SetCommandTimeout(configured);

        await new DatabaseHealthCheck<DbContext>(dbContext).CheckHealthAsync(CreateHealthContext());

        Assert.Equal(expected, command.CommandTimeout);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CheckHealthAsync_ReportsFailureBeforeQueryStarts(bool duringOpen)
    {
        var exception = new InvalidOperationException("Connection or command creation failed");
        var command = Substitute.For<DbCommand>();
        await using var connection = new ProbeConnection(command)
        {
            OpenFailure = duringOpen ? exception : null,
            CreateCommandFailure = duringOpen ? null : exception
        };
        await using var dbContext = CreateContext(connection);

        var health = await new DatabaseHealthCheck<DbContext>(dbContext)
            .CheckHealthAsync(CreateHealthContext(HealthStatus.Degraded));

        Assert.Equal(HealthStatus.Degraded, health.Status);
        Assert.Same(exception, health.Exception);
        Assert.Equal(false, health.Data["queryAttempted"]);
        Assert.False(health.Data.ContainsKey("queryDurationMilliseconds"));
        Assert.False(health.Data.ContainsKey("result"));
        Assert.Equal(duringOpen ? 0 : 1, connection.CloseCalls);
        await command.DidNotReceive().ExecuteScalarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CheckHealthAsync_PropagatesCancellationDuringOpen()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var command = Substitute.For<DbCommand>();
        await using var connection = new ProbeConnection(command);
        await using var dbContext = CreateContext(connection);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new DatabaseHealthCheck<DbContext>(dbContext)
                .CheckHealthAsync(CreateHealthContext(), cancellation.Token));

        Assert.Equal(0, connection.CloseCalls);
        await command.DidNotReceive().ExecuteScalarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CheckHealthAsync_PropagatesCancellationDuringQuery()
    {
        using var cancellation = new CancellationTokenSource();
        var command = Substitute.For<DbCommand>();
        command.ExecuteScalarAsync(cancellation.Token).Returns(_ =>
        {
            cancellation.Cancel();
            return Task.FromCanceled<object?>(cancellation.Token);
        });
        await using var connection = new ProbeConnection(command);
        await using var dbContext = CreateContext(connection);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new DatabaseHealthCheck<DbContext>(dbContext)
                .CheckHealthAsync(CreateHealthContext(), cancellation.Token));

        Assert.Equal(1, connection.CloseCalls);
        await command.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task CheckHealthAsync_ReportsDurationAfterQueryStartsEvenOnException()
    {
        var exception = new TimeoutException("Query timeout");
        var command = Substitute.For<DbCommand>();
        command.ExecuteScalarAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<object?>(exception));
        await using var connection = new ProbeConnection(command);
        await using var dbContext = CreateContext(connection);

        var health = await new DatabaseHealthCheck<DbContext>(dbContext).CheckHealthAsync(CreateHealthContext());

        Assert.Equal(HealthStatus.Unhealthy, health.Status);
        Assert.Equal(true, health.Data["queryAttempted"]);
        Assert.Contains("queryDurationMilliseconds", health.Data.Keys);
        Assert.True((double)health.Data["queryDurationMilliseconds"] >= 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CheckHealthAsync_PropagatesCancellationAndPreservesConnectionOwnership(bool alreadyOpen)
    {
        using var cancellation = new CancellationTokenSource();
        var command = Substitute.For<DbCommand>();
        command.ExecuteScalarAsync(cancellation.Token).Returns(_ =>
        {
            cancellation.Cancel();
            return Task.FromCanceled<object?>(cancellation.Token);
        });
        await using var connection = new ProbeConnection(command);
        if (alreadyOpen)
            connection.Open();
        await using var dbContext = CreateContext(connection);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new DatabaseHealthCheck<DbContext>(dbContext)
                .CheckHealthAsync(CreateHealthContext(), cancellation.Token));

        Assert.Equal(alreadyOpen ? ConnectionState.Open : ConnectionState.Closed, connection.State);
        await command.Received(1).DisposeAsync();
    }

    [Fact]
    public async Task CheckHealthAsync_ReportsUnrequestedCancellationAsFailure()
    {
        var exception = new OperationCanceledException("Provider canceled independently");
        var command = Substitute.For<DbCommand>();
        command.ExecuteScalarAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<object?>(exception));
        await using var connection = new ProbeConnection(command);
        await using var dbContext = CreateContext(connection);
        connection.Open();

        var health = await new DatabaseHealthCheck<DbContext>(dbContext)
            .CheckHealthAsync(CreateHealthContext(HealthStatus.Degraded));

        Assert.Equal(HealthStatus.Degraded, health.Status);
        Assert.Same(exception, health.Exception);
        Assert.Equal(ConnectionState.Open, connection.State);
    }

    [Fact]
    public async Task CheckHealthAsync_DoesNotHideConnectionCleanupFailure()
    {
        var exception = new InvalidOperationException("Connection cleanup failed");
        var command = Substitute.For<DbCommand>();
        command.ExecuteScalarAsync(Arg.Any<CancellationToken>()).Returns((object)1);
        await using var connection = new ProbeConnection(command) { CloseFailure = exception };
        await using var dbContext = CreateContext(connection);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new DatabaseHealthCheck<DbContext>(dbContext).CheckHealthAsync(CreateHealthContext()));

        Assert.Same(exception, actual);
        connection.CloseFailure = null;
    }

    private static DbContext CreateContext(DbConnection connection)
        => new(new DbContextOptionsBuilder().UseSqlServer(connection).Options);

    private static HealthCheckContext CreateHealthContext(HealthStatus failureStatus = HealthStatus.Unhealthy) => new()
    {
        Registration = new HealthCheckRegistration("database", _ => new ReadinessCheck(), failureStatus, null)
    };

    private sealed class ProbeConnection(DbCommand command) : DbConnection
    {
        private ConnectionState state;

        public Exception? OpenFailure { get; init; }
        public Exception? CreateCommandFailure { get; init; }
        public Exception? CloseFailure { get; set; }
        public int CloseCalls { get; private set; }

        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string ConnectionString { get; set; } = "";
        public override string Database => "test";
        public override string DataSource => "test";
        public override string ServerVersion => "16.0";
        public override ConnectionState State => state;
        public override void Open() => state = ConnectionState.Open;
        public override Task OpenAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (OpenFailure is { } exception)
                return Task.FromException(exception);
            Open();
            return Task.CompletedTask;
        }
        public override void Close()
        {
            CloseCalls++;
            if (CloseFailure is { } exception)
                throw exception;
            state = ConnectionState.Closed;
        }
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
        protected override DbCommand CreateDbCommand()
            => CreateCommandFailure is { } exception ? throw exception : command;
    }
}

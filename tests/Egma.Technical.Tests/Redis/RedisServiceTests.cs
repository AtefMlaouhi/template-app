using Egma.Technical.Redis;
using NSubstitute;
using StackExchange.Redis;
using Xunit;

namespace Egma.Technical.Tests.Redis;

public class RedisServiceTests
{
    private readonly IConnectionMultiplexer _connection;
    private readonly RedisConnectionOptions _options;
    private readonly IRedisService _service;

    public RedisServiceTests()
    {
        _connection = Substitute.For<IConnectionMultiplexer>();
        _options = new RedisConnectionOptions { ConnectionString = "localhost:6379" };
        _service = new Egma.Technical.Redis.RedisService(_connection, _options);
    }

    #region Constructor & Properties

    [Fact]
    public void Constructor_RejectsNullConnection()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new Egma.Technical.Redis.RedisService(null!, _options));
        Assert.Equal("connection", ex.ParamName);
    }

    [Fact]
    public void Constructor_RejectsNullOptions()
    {
        var ex = Assert.Throws<ArgumentNullException>(() =>
            new Egma.Technical.Redis.RedisService(_connection, null!));
        Assert.Equal("options", ex.ParamName);
    }

    [Fact]
    public void Connection_ReturnsProvidedMultiplexer()
    {
        Assert.Same(_connection, _service.Connection);
    }

    #endregion

    #region GetAsync

    [Fact]
    public async Task GetAsync_RejectsNullKey()
    {
        var ex = await Assert.ThrowsAsync<ArgumentNullException>(() =>
            _service.GetAsync(null!, CancellationToken.None));
        Assert.Equal("key", ex.ParamName);
    }

    [Fact]
    public async Task GetAsync_RejectsEmptyKey()
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetAsync("", CancellationToken.None));
        Assert.Equal("key", ex.ParamName);
    }

    [Fact]
    public async Task GetAsync_RejectsWhitespaceKey()
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.GetAsync("  ", CancellationToken.None));
        Assert.Equal("key", ex.ParamName);
    }

    [Fact]
    public async Task GetAsync_ReturnsValueWhenKeyExists()
    {
        var database = Substitute.For<IDatabase>();
        var redisValue = new RedisValue("test-value");
        database.StringGetAsync("mykey").Returns(redisValue);
        _connection.GetDatabase().Returns(database);

        var result = await _service.GetAsync("mykey");

        Assert.Equal("test-value", result);
        await database.Received(1).StringGetAsync("mykey");
    }

    [Fact]
    public async Task GetAsync_ReturnsNullWhenKeyNotExists()
    {
        var database = Substitute.For<IDatabase>();
        database.StringGetAsync("missing").Returns(RedisValue.Null);
        _connection.GetDatabase().Returns(database);

        var result = await _service.GetAsync("missing");

        Assert.Null(result);
    }

    [Fact]
    public async Task GetAsync_PropagatesCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var database = Substitute.For<IDatabase>();
        database.StringGetAsync("key").Returns(Task.FromException<RedisValue>(new OperationCanceledException()));
        _connection.GetDatabase().Returns(database);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            _service.GetAsync("key", cts.Token));
    }

    #endregion

    #region SetAsync

    [Fact]
    public async Task SetAsync_RejectsNullKey()
    {
        var ex = await Assert.ThrowsAsync<ArgumentNullException>(() =>
            _service.SetAsync(null!, "value"));
        Assert.Equal("key", ex.ParamName);
    }

    [Fact]
    public async Task SetAsync_RejectsEmptyKey()
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.SetAsync("", "value"));
        Assert.Equal("key", ex.ParamName);
    }

    [Fact]
    public async Task SetAsync_RejectsNullValue()
    {
        var ex = await Assert.ThrowsAsync<ArgumentNullException>(() =>
            _service.SetAsync("key", null!));
        Assert.Equal("value", ex.ParamName);
    }

    [Fact]
    public async Task SetAsync_SetsValueWithDefaultExpiration()
    {
        var database = Substitute.For<IDatabase>();
        database.StringSetAsync("mykey", "myvalue", Arg.Any<TimeSpan>()).Returns(true);
        _connection.GetDatabase().Returns(database);

        await _service.SetAsync("mykey", "myvalue");

        await database.Received(1).StringSetAsync("mykey", "myvalue",
            Arg.Is<TimeSpan>(t => t.TotalSeconds == 3600));
    }

    [Fact]
    public async Task SetAsync_SetsValueWithCustomExpiration()
    {
        var database = Substitute.For<IDatabase>();
        database.StringSetAsync("mykey", "myvalue", Arg.Any<TimeSpan>()).Returns(true);
        _connection.GetDatabase().Returns(database);
        var customTtl = TimeSpan.FromMinutes(5);

        await _service.SetAsync("mykey", "myvalue", customTtl);

        await database.Received(1).StringSetAsync("mykey", "myvalue", customTtl);
    }

    [Fact]
    public async Task SetAsync_PropagatesCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var database = Substitute.For<IDatabase>();
        database.StringSetAsync("key", "value", Arg.Any<TimeSpan>()).Returns(Task.FromException<bool>(new OperationCanceledException()));
        _connection.GetDatabase().Returns(database);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            _service.SetAsync("key", "value", null, cts.Token));
    }

    #endregion

    #region DeleteAsync

    [Fact]
    public async Task DeleteAsync_RejectsNullKey()
    {
        var ex = await Assert.ThrowsAsync<ArgumentNullException>(() =>
            _service.DeleteAsync(null!));
        Assert.Equal("key", ex.ParamName);
    }

    [Fact]
    public async Task DeleteAsync_RejectsEmptyKey()
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.DeleteAsync(""));
        Assert.Equal("key", ex.ParamName);
    }

    [Fact]
    public async Task DeleteAsync_ReturnsTrueWhenKeyDeleted()
    {
        var database = Substitute.For<IDatabase>();
        database.KeyDeleteAsync("mykey").Returns(true);
        _connection.GetDatabase().Returns(database);

        var result = await _service.DeleteAsync("mykey");

        Assert.True(result);
        await database.Received(1).KeyDeleteAsync("mykey");
    }

    [Fact]
    public async Task DeleteAsync_ReturnsFalseWhenKeyNotExists()
    {
        var database = Substitute.For<IDatabase>();
        database.KeyDeleteAsync("missing").Returns(false);
        _connection.GetDatabase().Returns(database);

        var result = await _service.DeleteAsync("missing");

        Assert.False(result);
    }

    [Fact]
    public async Task DeleteAsync_PropagatesCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var database = Substitute.For<IDatabase>();
        database.KeyDeleteAsync("key").Returns(Task.FromException<bool>(new OperationCanceledException()));
        _connection.GetDatabase().Returns(database);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            _service.DeleteAsync("key", cts.Token));
    }

    #endregion

    #region ExistsAsync

    [Fact]
    public async Task ExistsAsync_RejectsNullKey()
    {
        var ex = await Assert.ThrowsAsync<ArgumentNullException>(() =>
            _service.ExistsAsync(null!));
        Assert.Equal("key", ex.ParamName);
    }

    [Fact]
    public async Task ExistsAsync_ReturnsTrueWhenKeyExists()
    {
        var database = Substitute.For<IDatabase>();
        database.KeyExistsAsync("mykey").Returns(true);
        _connection.GetDatabase().Returns(database);

        var result = await _service.ExistsAsync("mykey");

        Assert.True(result);
    }

    [Fact]
    public async Task ExistsAsync_ReturnsFalseWhenKeyNotExists()
    {
        var database = Substitute.For<IDatabase>();
        database.KeyExistsAsync("missing").Returns(false);
        _connection.GetDatabase().Returns(database);

        var result = await _service.ExistsAsync("missing");

        Assert.False(result);
    }

    [Fact]
    public async Task ExistsAsync_PropagatesCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var database = Substitute.For<IDatabase>();
        database.KeyExistsAsync("key").Returns(Task.FromException<bool>(new OperationCanceledException()));
        _connection.GetDatabase().Returns(database);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            _service.ExistsAsync("key", cts.Token));
    }

    #endregion

    #region IncrementAsync

    [Fact]
    public async Task IncrementAsync_RejectsNullKey()
    {
        var ex = await Assert.ThrowsAsync<ArgumentNullException>(() =>
            _service.IncrementAsync(null!));
        Assert.Equal("key", ex.ParamName);
    }

    [Fact]
    public async Task IncrementAsync_IncrementsByOneByDefault()
    {
        var database = Substitute.For<IDatabase>();
        database.StringIncrementAsync("counter", 1).Returns(42);
        _connection.GetDatabase().Returns(database);

        var result = await _service.IncrementAsync("counter");

        Assert.Equal(42, result);
        await database.Received(1).StringIncrementAsync("counter", 1);
    }

    [Fact]
    public async Task IncrementAsync_IncrementsByCustomValue()
    {
        var database = Substitute.For<IDatabase>();
        database.StringIncrementAsync("counter", 5).Returns(50);
        _connection.GetDatabase().Returns(database);

        var result = await _service.IncrementAsync("counter", 5);

        Assert.Equal(50, result);
        await database.Received(1).StringIncrementAsync("counter", 5);
    }

    [Fact]
    public async Task IncrementAsync_ReturnsNewValue()
    {
        var database = Substitute.For<IDatabase>();
        database.StringIncrementAsync("counter", 1).Returns(100);
        _connection.GetDatabase().Returns(database);

        var result = await _service.IncrementAsync("counter");

        Assert.Equal(100, result);
    }

    [Fact]
    public async Task IncrementAsync_PropagatesCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var database = Substitute.For<IDatabase>();
        database.StringIncrementAsync("counter", Arg.Any<long>()).Returns(Task.FromException<long>(new OperationCanceledException()));
        _connection.GetDatabase().Returns(database);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            _service.IncrementAsync("counter", cancellationToken: cts.Token));
    }

    #endregion

    #region GetTimeToLiveAsync

    [Fact]
    public async Task GetTimeToLiveAsync_RejectsNullKey()
    {
        var ex = await Assert.ThrowsAsync<ArgumentNullException>(() =>
            _service.GetTimeToLiveAsync(null!));
        Assert.Equal("key", ex.ParamName);
    }

    [Fact]
    public async Task GetTimeToLiveAsync_ReturnsTimeSpanWhenKeyHasTtl()
    {
        var database = Substitute.For<IDatabase>();
        var ttl = TimeSpan.FromSeconds(100);
        database.KeyTimeToLiveAsync("mykey").Returns(ttl);
        _connection.GetDatabase().Returns(database);

        var result = await _service.GetTimeToLiveAsync("mykey");

        Assert.Equal(ttl, result);
    }

    [Fact]
    public async Task GetTimeToLiveAsync_ReturnsNullWhenKeyNotExists()
    {
        var database = Substitute.For<IDatabase>();
        database.KeyTimeToLiveAsync("missing").Returns((TimeSpan?)null);
        _connection.GetDatabase().Returns(database);

        var result = await _service.GetTimeToLiveAsync("missing");

        Assert.Null(result);
    }

    [Fact]
    public async Task GetTimeToLiveAsync_ReturnsNullWhenKeyHasNoExpiration()
    {
        var database = Substitute.For<IDatabase>();
        database.KeyTimeToLiveAsync("persistent").Returns(TimeSpan.FromMilliseconds(-1));
        _connection.GetDatabase().Returns(database);

        var result = await _service.GetTimeToLiveAsync("persistent");

        Assert.Null(result);
    }

    [Fact]
    public async Task GetTimeToLiveAsync_PropagatesCancellation()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var database = Substitute.For<IDatabase>();
        database.KeyTimeToLiveAsync("key").Returns(Task.FromException<TimeSpan?>(new OperationCanceledException()));
        _connection.GetDatabase().Returns(database);

        await Assert.ThrowsAsync<OperationCanceledException>(() =>
            _service.GetTimeToLiveAsync("key", cts.Token));
    }

    #endregion
}

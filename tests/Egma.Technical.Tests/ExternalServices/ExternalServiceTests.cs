using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Egma.Technical.Abstractions.ExternalServices;
using Egma.Technical.Correlation;
using Egma.Technical.ExternalServices;
using ErrorOr;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Refit;

namespace Egma.Technical.Tests.ExternalServices;

public sealed class ExternalServiceTests
{
    [Theory]
    [InlineData("ambient", null, "ambient")]
    [InlineData("ambient", "explicit", "explicit")]
    [InlineData("ambient", " ", "ambient")]
    [InlineData(null, "explicit", "explicit")]
    [InlineData(null, null, null)]
    public async Task AddExternalService_PropagatesCorrelationAndAddsFreshBearerToken(
        string? ambient, string? explicitId, string? expectedId)
    {
        var configuration = Configuration();
        var repository = TokenRepository();
        using var provider = CreateProvider(configuration, repository, (request, cancellationToken) =>
        {
            Assert.Equal("https://partner.example/value", request.RequestUri!.AbsoluteUri);
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Equal("access-token", request.Headers.Authorization.Parameter);
            var actualId = Assert.Single(request.Headers.GetValues(CorrelationContext.HeaderName));
            if (expectedId is not null)
                Assert.Equal(expectedId, actualId);
            else
                Assert.True(Guid.TryParseExact(actualId, "N", out _));
            Assert.Equal(actualId, CorrelationContext.Current);
            return Task.FromResult(Response());
        });
        using var scope = ambient is null ? null : CorrelationContext.Begin(ambient);
        var previous = CorrelationContext.Current;

        Assert.Equal("ok", await provider.GetRequiredService<ITestExternalService>().GetAsync(explicitId));

        Assert.Equal(previous, CorrelationContext.Current);
        await repository.Received(1).GetAccessTokenAsync(
            Arg.Is<IConfigurationSection>(section => section.Path == configuration.GetSection("OAuth2").Path),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddExternalService_UsesCurrentTraceIdWhenCorrelationIsAbsent()
    {
        using var parent = new Activity("parent").SetIdFormat(ActivityIdFormat.W3C).Start();
        using var provider = CreateProvider(Configuration(), TokenRepository(), (request, _) =>
        {
            Assert.Equal(parent.TraceId.ToHexString(), Assert.Single(request.Headers.GetValues(CorrelationContext.HeaderName)));
            return Task.FromResult(Response());
        });

        await provider.GetRequiredService<ITestExternalService>().GetAsync();
    }

    [Fact]
    public async Task CorrelationHandler_DoesNotOverwriteParentSpanCorrelation()
    {
        using var parent = new Activity("parent").SetIdFormat(ActivityIdFormat.W3C).Start();
        parent.SetTag("application.correlation_id", "parent-correlation");
        using var scope = CorrelationContext.Begin("parent-correlation");
        using var invoker = new HttpMessageInvoker(new ExternalServiceCorrelationHandler
        {
            InnerHandler = new StubExternalServiceHandler((request, _) =>
            {
                Assert.Equal("outgoing-correlation", CorrelationContext.Current);
                return Task.FromResult(Response());
            })
        });
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://partner.example/value");
        request.Headers.Add(CorrelationContext.HeaderName, "outgoing-correlation");

        using var response = await invoker.SendAsync(request, CancellationToken.None);

        Assert.Equal("parent-correlation", parent.GetTagItem("application.correlation_id"));
        Assert.Equal("parent-correlation", CorrelationContext.Current);
    }

    [Fact]
    public async Task AddExternalService_IsolatesConcurrentCorrelationScopes()
    {
        using var provider = CreateProvider(Configuration(), TokenRepository(), async (request, cancellationToken) =>
        {
            var correlationId = Assert.Single(request.Headers.GetValues(CorrelationContext.HeaderName));
            await Task.Delay(10, cancellationToken);
            Assert.Equal(correlationId, CorrelationContext.Current);
            return Response(correlationId);
        });
        var api = provider.GetRequiredService<ITestExternalService>();
        var previous = CorrelationContext.Current;

        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(async index =>
        {
            var correlationId = $"request-{index}";
            using var scope = CorrelationContext.Begin(correlationId);
            return await api.GetAsync();
        }));

        Assert.Equal(Enumerable.Range(0, 8).Select(index => $"request-{index}"), results);
        Assert.Equal(previous, CorrelationContext.Current);
    }

    [Fact]
    public async Task AddExternalService_KeepsConfigurationAndTokensIsolatedBetweenApis()
    {
        var first = Configuration("First", "https://first.example");
        var second = Configuration("Second", "https://second.example");
        var repository = Substitute.For<IAuthTokenRepository>();
        repository.GetAccessTokenAsync(Arg.Any<IConfigurationSection>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult<ErrorOr<string>>(call.Arg<IConfigurationSection>()["clientId"]!));
        var services = new ServiceCollection();
        services.AddSingleton(repository);
        services.AddExternalService<ITestExternalService>(first)
            .ConfigurePrimaryHttpMessageHandler(() => new StubExternalServiceHandler(Check));
        services.AddExternalService<ISecondaryTestExternalService>(second)
            .ConfigurePrimaryHttpMessageHandler(() => new StubExternalServiceHandler(Check));
        using var provider = services.BuildServiceProvider();

        Assert.Equal("First-client", await provider.GetRequiredService<ITestExternalService>().GetAsync());
        Assert.Equal("Second-client", await provider.GetRequiredService<ISecondaryTestExternalService>().GetAsync());

        static Task<HttpResponseMessage> Check(HttpRequestMessage request, CancellationToken _)
        {
            var token = request.Headers.Authorization!.Parameter;
            Assert.Equal(request.RequestUri!.Host.StartsWith("first", StringComparison.Ordinal) ? "First-client" : "Second-client", token);
            return Task.FromResult(Response(token!));
        }
    }

    [Fact]
    public async Task AddExternalService_UsesConfiguredRefitSerializer()
    {
        var settings = new RefitSettings
        {
            ContentSerializer = new SystemTextJsonContentSerializer(new JsonSerializerOptions
            {
                DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower
            })
        };
        using var provider = CreateProvider(Configuration(), TokenRepository(), async (request, cancellationToken) =>
        {
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Assert.Equal("{\"test_key\":\"value\"}", body);
            return Response();
        }, settings);

        Assert.Equal("ok", await provider.GetRequiredService<ITestExternalService>()
            .PostAsync(new Dictionary<string, string> { ["TestKey"] = "value" }));
    }

    [Fact]
    public async Task AddExternalService_UsesNamedOAuth2ClientAndCachesToken()
    {
        var services = new ServiceCollection();
        services.AddMemoryCache();
        var tokenRequests = 0;
        var apiRequests = 0;
        services.AddAuthTokenRepository("Partner.OAuth2").ConfigurePrimaryHttpMessageHandler(() =>
            new StubExternalServiceHandler((request, _) =>
            {
                Assert.Equal("https://identity.example/token", request.RequestUri!.AbsoluteUri);
                Interlocked.Increment(ref tokenRequests);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { access_token = "cached-token", expires_in = 60 })
                });
            }));
        services.AddExternalService<ITestExternalService>(Configuration(overrides: new()
        {
            ["OAuth2:httpClientName"] = "Partner.OAuth2"
        })).ConfigurePrimaryHttpMessageHandler(() => new StubExternalServiceHandler((request, _) =>
        {
            Assert.Equal("cached-token", request.Headers.Authorization!.Parameter);
            Interlocked.Increment(ref apiRequests);
            return Task.FromResult(Response());
        }));
        using var provider = services.BuildServiceProvider();
        var api = provider.GetRequiredService<ITestExternalService>();

        await api.GetAsync();
        await api.GetAsync();

        Assert.Equal(1, tokenRequests);
        Assert.Equal(2, apiRequests);
    }

    [Fact]
    public async Task AddExternalService_BlocksBusinessRequestWhenTokenAcquisitionFails()
    {
        var repository = TokenRepository();
        repository.GetAccessTokenAsync(Arg.Any<IConfigurationSection>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ErrorOr<string>>(Error.Failure("OAuth2.Unavailable", "sensitive-token-details")));
        var requests = 0;
        using var provider = CreateProvider(Configuration(), repository, (_, _) =>
        {
            requests++;
            return Task.FromResult(Response());
        });

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            provider.GetRequiredService<ITestExternalService>().GetAsync());

        Assert.Equal(0, requests);
        Assert.Equal(HttpStatusCode.BadGateway, exception.StatusCode);
        Assert.DoesNotContain("sensitive", exception.Content ?? string.Empty);
        Assert.DoesNotContain("sensitive", exception.Message);
    }

    [Fact]
    public async Task AddExternalService_PreservesCancellationDuringTokenAcquisition()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var repository = TokenRepository();
        repository.GetAccessTokenAsync(Arg.Any<IConfigurationSection>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                entered.SetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, call.Arg<CancellationToken>());
                return (ErrorOr<string>)"unreachable";
            });
        var requests = 0;
        using var provider = CreateProvider(Configuration(), repository, (_, _) =>
        {
            requests++;
            return Task.FromResult(Response());
        });
        using var cancellation = new CancellationTokenSource();
        var pending = provider.GetRequiredService<ITestExternalService>().GetAsync(cancellationToken: cancellation.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));

        cancellation.Cancel();

        var exception = await Assert.ThrowsAsync<ApiRequestException>(() => pending);
        Assert.IsAssignableFrom<OperationCanceledException>(exception.InnerException);
        Assert.Equal(0, requests);
    }

    [Theory]
    [InlineData("success")]
    [InlineData("http")]
    [InlineData("network")]
    [InlineData("auth")]
    [InlineData("timeout")]
    [InlineData("canceled")]
    public async Task AddExternalService_RecordsSafeTracesMetricsAndLogs(string scenario)
    {
        var configuration = Configuration($"Telemetry-{scenario}");
        var activities = new ConcurrentBag<Activity>();
        using var activityListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == ExternalServiceTelemetry.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activities.Add
        };
        ActivitySource.AddActivityListener(activityListener);
        var measurements = new ConcurrentBag<(string Name, double Value, Dictionary<string, object?> Tags)>();
        using var meterListener = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == ExternalServiceTelemetry.SourceName)
                    listener.EnableMeasurementEvents(instrument);
            }
        };
        meterListener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
            measurements.Add((instrument.Name, value, tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value))));
        meterListener.SetMeasurementEventCallback<double>((instrument, value, tags, _) =>
            measurements.Add((instrument.Name, value, tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value))));
        meterListener.Start();
        var repository = TokenRepository();
        if (scenario == "auth")
            repository.GetAccessTokenAsync(Arg.Any<IConfigurationSection>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<ErrorOr<string>>(Error.Failure("OAuth2.Unavailable", "sensitive-token-details")));
        var logger = Substitute.For<ILogger>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        var loggerFactory = Substitute.For<ILoggerFactory>();
        loggerFactory.CreateLogger(Arg.Any<string>()).Returns(logger);
        using var cancellation = new CancellationTokenSource();
        using var provider = CreateProvider(Configuration($"Telemetry-{scenario}",
            timeout: scenario == "canceled" ? Timeout.InfiniteTimeSpan : null), repository, (_, token) =>
        {
            if (scenario == "network")
                throw new HttpRequestException("sensitive-network-details");
            if (scenario == "timeout")
                throw new TaskCanceledException("sensitive-timeout-details");
            if (scenario == "canceled")
            {
                cancellation.Cancel();
                return Task.FromCanceled<HttpResponseMessage>(token);
            }
            return Task.FromResult(Response("sensitive-body",
                scenario == "http" ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.OK));
        }, logger: new Logger<ExternalServiceObservabilityHandler>(loggerFactory));
        using var parent = new Activity("parent").SetIdFormat(ActivityIdFormat.W3C).Start();
        var api = provider.GetRequiredService<ITestExternalService>();

        if (scenario == "success")
            await api.GetAsync(cancellationToken: cancellation.Token);
        else if (scenario != "canceled")
        {
            var exception = await Assert.ThrowsAsync<ApiException>(() => api.GetAsync(cancellationToken: cancellation.Token));
            Assert.Equal(scenario switch
            {
                "http" => HttpStatusCode.ServiceUnavailable,
                "timeout" => HttpStatusCode.GatewayTimeout,
                _ => HttpStatusCode.BadGateway
            }, exception.StatusCode);
        }
        else
            Assert.IsAssignableFrom<OperationCanceledException>((await Assert.ThrowsAsync<ApiRequestException>(() =>
                api.GetAsync(cancellationToken: cancellation.Token))).InnerException);

        var activity = Assert.Single(activities, activity =>
            Equals(activity.GetTagItem("external_service.name"), configuration.Path));
        var outcome = scenario == "success" ? "success" : scenario == "canceled" ? "canceled" : "failure";
        Assert.Equal(parent.TraceId, activity.TraceId);
        Assert.Equal(parent.SpanId, activity.ParentSpanId);
        Assert.Equal(ActivityKind.Internal, activity.Kind);
        Assert.Equal(outcome, activity.GetTagItem("external_service.outcome"));
        if (scenario is "network" or "auth" or "timeout")
            Assert.Equal(scenario == "timeout" ? 504 : 502, activity.GetTagItem("http.response.status_code"));
        Assert.Equal(parent.TraceId.ToHexString(), activity.GetTagItem("application.correlation_id"));
        Assert.Equal(scenario == "success" ? ActivityStatusCode.Unset : ActivityStatusCode.Error, activity.Status);
        Assert.DoesNotContain("sensitive", string.Join(" ", activity.TagObjects.Select(tag => tag.Value)));
        Assert.Same(parent, Activity.Current);
        var recorded = measurements.Where(measurement => Equals(measurement.Tags["external_service.name"], configuration.Path)).ToArray();
        Assert.Equal(2, recorded.Length);
        Assert.Equal(1, Assert.Single(recorded, measurement => measurement.Name == "egma.external_services.requests").Value);
        Assert.True(Assert.Single(recorded, measurement => measurement.Name == "egma.external_services.duration").Value >= 0);
        Assert.All(recorded, measurement => Assert.Equal(outcome, measurement.Tags["external_service.outcome"]));
        var logs = logger.ReceivedCalls().Where(call => call.GetMethodInfo().Name == "Log")
            .Select(call => call.GetArguments()[2]?.ToString()).ToArray();
        Assert.NotEmpty(logs);
        Assert.All(logs, log => Assert.DoesNotContain("sensitive", log));
        Assert.All(logs, log => Assert.Contains(parent.TraceId.ToHexString(), log));
    }

    [Fact]
    public async Task AddExternalService_PropagatesW3CTraceContextOverHttp()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var activityListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is ExternalServiceTelemetry.SourceName or "System.Net.Http",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded
        };
        ActivitySource.AddActivityListener(activityListener);
        using var parent = new Activity("parent").SetIdFormat(ActivityIdFormat.W3C).Start();
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var incoming = ReceiveAsync();
        var services = new ServiceCollection();
        services.AddSingleton(TokenRepository());
        services.AddExternalService<ITestExternalService>(Configuration(baseUrl: $"http://127.0.0.1:{port}"));
        using var provider = services.BuildServiceProvider();

        Assert.Equal("ok", await provider.GetRequiredService<ITestExternalService>()
            .GetAsync(cancellationToken: cancellation.Token));
        var headers = await incoming;

        Assert.StartsWith($"00-{parent.TraceId.ToHexString()}-", headers["traceparent"]);
        Assert.Equal(parent.TraceId.ToHexString(), headers[CorrelationContext.HeaderName]);
        Assert.Equal("Bearer access-token", headers["Authorization"]);

        async Task<Dictionary<string, string>> ReceiveAsync()
        {
            using var connection = await listener.AcceptTcpClientAsync(cancellation.Token);
            await using var stream = connection.GetStream();
            using var reader = new StreamReader(stream, leaveOpen: true);
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            await reader.ReadLineAsync(cancellation.Token);
            while (await reader.ReadLineAsync(cancellation.Token) is { Length: > 0 } line)
            {
                var separator = line.IndexOf(':');
                headers.Add(line[..separator], line[(separator + 1)..].Trim());
            }
            await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 2\r\nConnection: close\r\n\r\nok"), cancellation.Token);
            return headers;
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/relative")]
    [InlineData("ftp://partner.example")]
    public void AddExternalService_RejectsInvalidBaseUrl(string? baseUrl)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => new ServiceCollection()
            .AddExternalService<ITestExternalService>(Configuration(overrides: new() { ["BaseUrl"] = baseUrl })));

        Assert.Contains("ExternalServices:Partner:BaseUrl", exception.Message);
    }

    [Fact]
    public void AddExternalService_RejectsMissingOAuth2Configuration()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Partner:BaseUrl"] = "https://partner.example"
        }).Build().GetSection("Partner");

        Assert.Throws<InvalidOperationException>(() =>
            new ServiceCollection().AddExternalService<ITestExternalService>(configuration));
    }

    [Fact]
    public async Task AddExternalService_ExplicitlyDisablesOAuth2ForPublicClients()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Public:BaseUrl"] = "https://public.example",
            ["Public:UseOAuth2"] = "false"
        }).Build().GetSection("Public");
        var repository = TokenRepository();
        var services = new ServiceCollection();
        services.AddSingleton(repository);
        services.AddExternalService<ITestExternalService>(configuration)
            .ConfigurePrimaryHttpMessageHandler(() => new StubExternalServiceHandler((request, _) =>
            {
                Assert.Equal("https://public.example/value", request.RequestUri!.AbsoluteUri);
                Assert.NotEmpty(request.Headers.GetValues(CorrelationContext.HeaderName));
                Assert.Equal("stale-token", request.Headers.Authorization!.Parameter);
                return Task.FromResult(Response());
            }));
        using var provider = services.BuildServiceProvider();

        Assert.Equal("ok", await provider.GetRequiredService<ITestExternalService>().GetAsync());

        await repository.DidNotReceive().GetAccessTokenAsync(Arg.Any<IConfigurationSection>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AddExternalService_LogsAndPreservesEveryHttpErrorStatus(bool useOAuth2)
    {
        var statusCode = 400;
        var logger = Substitute.For<ILogger>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        var loggerFactory = Substitute.For<ILoggerFactory>();
        loggerFactory.CreateLogger(Arg.Any<string>()).Returns(logger);
        var repository = TokenRepository();
        using var provider = CreateProvider(Configuration(overrides: new()
        {
            ["UseOAuth2"] = useOAuth2.ToString()
        }), repository, (_, _) =>
            Task.FromResult(Response("sensitive-response-body", (HttpStatusCode)statusCode)),
            errorLogger: new Logger<ExternalServiceErrorHandler>(loggerFactory));
        var api = provider.GetRequiredService<ITestExternalService>();

        for (; statusCode <= 599; statusCode++)
        {
            var exception = await Assert.ThrowsAsync<ApiException>(() => api.GetAsync());
            Assert.Equal((HttpStatusCode)statusCode, exception.StatusCode);
            Assert.Equal("sensitive-response-body", exception.Content);
        }

        var warnings = logger.ReceivedCalls().Where(call => call.GetMethodInfo().Name == "Log"
                && Equals(call.GetArguments()[0], LogLevel.Warning))
            .Select(call => call.GetArguments()[2]!.ToString()).ToArray();
        Assert.Equal(200, warnings.Length);
        Assert.All(warnings, message => Assert.DoesNotContain("sensitive", message));
        if (!useOAuth2)
            await repository.DidNotReceive().GetAccessTokenAsync(Arg.Any<IConfigurationSection>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public async Task AddExternalService_AppliesTimeoutToTokenAcquisitionAndSending(bool useOAuth2, bool duringTokenAcquisition)
    {
        var repository = TokenRepository();
        if (duringTokenAcquisition)
            repository.GetAccessTokenAsync(Arg.Any<IConfigurationSection>(), Arg.Any<CancellationToken>())
                .Returns(async call =>
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, call.Arg<CancellationToken>());
                    return (ErrorOr<string>)"unreachable";
                });
        var requests = 0;
        using var provider = CreateProvider(Configuration(
            timeout: TimeSpan.FromMilliseconds(50),
            overrides: new() { ["UseOAuth2"] = useOAuth2.ToString() }), repository, async (_, cancellationToken) =>
        {
            requests++;
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return Response();
        });
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        var exception = await Assert.ThrowsAsync<ApiException>(() =>
            provider.GetRequiredService<ITestExternalService>().GetAsync(cancellationToken: cancellation.Token));

        Assert.Equal(HttpStatusCode.GatewayTimeout, exception.StatusCode);
        Assert.False(cancellation.IsCancellationRequested);
        Assert.Equal(duringTokenAcquisition ? 0 : 1, requests);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-2L)]
    [InlineData(2147483648L)]
    public void AddExternalService_RejectsInvalidTimeoutBeforeRegisteringServices(long milliseconds)
    {
        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(() => services.AddExternalService<ITestExternalService>(
            Configuration(overrides: new()
            {
                ["Timeout"] = TimeSpan.FromMilliseconds(milliseconds).ToString("c", CultureInfo.InvariantCulture)
            })));

        Assert.Empty(services);
    }

    [Fact]
    public void AddExternalService_RejectsNullArguments()
    {
        Assert.Throws<ArgumentNullException>(() =>
            ExternalServiceCollectionExtensions.AddExternalService<ITestExternalService>(null!, Configuration()));
        Assert.Throws<ArgumentNullException>(() =>
            new ServiceCollection().AddExternalService<ITestExternalService>(null!));
    }

    [Fact]
    public void AddExternalService_RejectsClassesBeforeRegisteringServices()
    {
        var services = new ServiceCollection();

        Assert.Throws<ArgumentException>(() =>
            services.AddExternalService<InvalidTestExternalService>(Configuration()));

        Assert.Empty(services);
    }

    private static ServiceProvider CreateProvider(
        IConfigurationSection configuration,
        IAuthTokenRepository repository,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send,
        RefitSettings? settings = null,
        ILogger<ExternalServiceObservabilityHandler>? logger = null,
        ILogger<ExternalServiceErrorHandler>? errorLogger = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(repository);
        if (logger is not null)
            services.AddSingleton(logger);
        if (errorLogger is not null)
            services.AddSingleton(errorLogger);
        services.AddExternalService<ITestExternalService>(configuration, settings)
            .ConfigurePrimaryHttpMessageHandler(() => new StubExternalServiceHandler(send));
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private static IAuthTokenRepository TokenRepository()
    {
        var repository = Substitute.For<IAuthTokenRepository>();
        repository.GetAccessTokenAsync(Arg.Any<IConfigurationSection>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ErrorOr<string>>("access-token"));
        return repository;
    }

    private static IConfigurationSection Configuration(
        string name = "Partner",
        string baseUrl = "https://partner.example",
        TimeSpan? timeout = null,
        Dictionary<string, string?>? overrides = null)
    {
        var values = new Dictionary<string, string?>
        {
            ["BaseUrl"] = baseUrl,
            ["Timeout"] = timeout?.ToString("c", CultureInfo.InvariantCulture),
            ["UseOAuth2"] = "true",
            ["OAuth2:tokenUrl"] = "https://identity.example/token",
            ["OAuth2:clientId"] = $"{name}-client",
            ["OAuth2:clientSecret"] = "test-secret"
        };
        if (overrides is not null)
            foreach (var pair in overrides)
                values[pair.Key] = pair.Value;
        return new ConfigurationBuilder()
            .AddInMemoryCollection(values.ToDictionary(pair => $"ExternalServices:{name}:{pair.Key}", pair => pair.Value))
            .Build().GetSection($"ExternalServices:{name}");
    }

    private static HttpResponseMessage Response(string content = "ok", HttpStatusCode statusCode = HttpStatusCode.OK)
        => new(statusCode) { Content = new StringContent(content) };
}

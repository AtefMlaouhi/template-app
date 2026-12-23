using System.Net;
using System.Net.Http.Json;
using System.Diagnostics;
using Egma.Technical.Abstractions.Repositories;
using Egma.Technical.Correlation;
using Egma.Template.Application.Abstractions.ExternalServices;
using Egma.Template.Application.Abstractions.Repositories;
using Egma.Template.Application.Features.Items.Commands.Create;
using Egma.Template.Application.Tests.Helpers;
using Egma.Template.Domain.Items;
using Egma.Template.Infrastructure.ExternalServices.GitHub;
using Egma.Template.Infrastructure.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging;
using Refit;

namespace Egma.Template.Application.Tests.Features.Items;

public sealed class GitHubItemCreationTests
{
    private static readonly string[] ReferentialUrls =
    [
        "https://api.github.com/accounts",
        "https://api.github.com/legalentities",
        "https://api.github.com/legalentities/70",
        "https://api.github.com/parties",
        "https://api.github.com/parties/13537598"
    ];

    [Theory]
    [InlineData("success")]
    [InlineData("unavailable")]
    [InlineData("rate-limited")]
    [InlineData("network")]
    [InlineData("timeout")]
    [InlineData("client-timeout")]
    public async Task Create_CallsAuthenticatedGitHubBeforeAddingItem_AndCommitsRegardlessOfGitHubOutcome(string outcome)
    {
        var events = new List<string>();
        var urls = new List<string>();
        var logger = Substitute.For<ILogger>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        using var provider = CreateProvider((request, cancellationToken) =>
        {
            events.Add("github");
            urls.Add(request.RequestUri!.AbsoluteUri);
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Null(request.Content);
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Equal("github-test-access-token", request.Headers.Authorization.Parameter);
            Assert.Equal("Egma.Template/1.0", request.Headers.UserAgent.ToString());
            Assert.Contains(request.Headers.Accept, header => header.MediaType == "application/vnd.github+json");
            Assert.Equal("create-item-correlation", Assert.Single(request.Headers.GetValues(CorrelationContext.HeaderName)));
            if (outcome == "network")
                throw new HttpRequestException("sensitive-failure-details");
            if (outcome == "timeout")
                throw new TaskCanceledException("sensitive-failure-details");
            if (outcome == "client-timeout")
                return WaitForTimeoutAsync(cancellationToken);
            return Task.FromResult(new HttpResponseMessage(outcome switch
            {
                "unavailable" => HttpStatusCode.ServiceUnavailable,
                "rate-limited" => HttpStatusCode.TooManyRequests,
                _ => HttpStatusCode.OK
            })
            { Content = new StringContent("sensitive-response-body") });
        }, logger);
        using var scope = provider.CreateScope();
        using var correlation = CorrelationContext.Begin("create-item-correlation");
        var repository = Substitute.For<IItemRepository>();
        var unitOfWork = Substitute.For<IUnityOfWork>();
        var createdAt = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc);
        Item? added = null;
        repository.When(value => value.AddAsync(Arg.Any<Item>(), Arg.Any<CancellationToken>())).Do(call =>
        {
            events.Add("add");
            added = call.Arg<Item>();
        });
        unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            events.Add("commit");
            added!.CreatedAt = createdAt;
            return ErrorOrFactory.From(1);
        });
        var gitHub = scope.ServiceProvider.GetRequiredService<IGitHubService>();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        var startedAt = Stopwatch.GetTimestamp();

        var result = await TransactionalCommandHandler.Create(unitOfWork,
                postCommit => new CreateItemCommandHandler(repository, postCommit, gitHub))
            .Handle(new CreateItemCommand("Apple", "sensitive item description"), cancellation.Token);

        Assert.False(result.IsError);
        Assert.Equal("Apple", result.Value.Name);
        Assert.Equal("sensitive item description", result.Value.Description);
        Assert.Equal(createdAt, result.Value.CreatedAt);
        // Every referential call succeeds or the service stops at the first failure; the item is created either way.
        var expectedUrls = outcome == "success" ? ReferentialUrls : ReferentialUrls[..1];
        Assert.Equal(expectedUrls, urls);
        Assert.Equal(Enumerable.Repeat("github", expectedUrls.Length).Concat(["add", "commit"]), events);
        await repository.Received(1).AddAsync(Arg.Any<Item>(), Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
        var warnings = logger.ReceivedCalls().Where(call => call.GetMethodInfo().Name == "Log"
                && Equals(call.GetArguments()[0], LogLevel.Warning))
            .Select(call => call.GetArguments()[2]?.ToString()).ToArray();
        if (outcome == "success")
            Assert.Empty(warnings);
        else
        {
            Assert.NotEmpty(warnings);
            Assert.Contains(warnings, message => message!.Contains("ExternalServices:GitHub", StringComparison.Ordinal));
        }
        Assert.All(warnings, message => Assert.DoesNotContain("sensitive", message));
        if (outcome is "timeout" or "client-timeout")
            Assert.Contains(warnings, message => message!.Contains("failure Timeout", StringComparison.Ordinal));
        if (outcome == "client-timeout")
            Assert.InRange(Stopwatch.GetElapsedTime(startedAt).TotalSeconds, 2.5, 5);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GitHubClient_ReturnsExplicitFailureResponseAndLogsTransportErrors(bool timeout)
    {
        var logger = Substitute.For<ILogger>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        using var provider = CreateProvider((_, _) => Task.FromException<HttpResponseMessage>(
            timeout ? new TaskCanceledException("sensitive-timeout") : new HttpRequestException("sensitive-network")), logger);
        using var scope = provider.CreateScope();

        using var response = await scope.ServiceProvider.GetRequiredService<IGitHubApi>()
            .GetAccountsAsync(CancellationToken.None);

        Assert.False(response.IsSuccessStatusCode);
        Assert.Equal(timeout ? HttpStatusCode.GatewayTimeout : HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Equal(ReferentialUrls[0], response.RequestMessage!.RequestUri!.AbsoluteUri);
        Assert.Contains(logger.ReceivedCalls(), call => call.GetMethodInfo().Name == "Log"
            && Equals(call.GetArguments()[0], LogLevel.Warning));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Create_DoesNotSwallowCallerCancellation(bool duringTokenAcquisition)
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        async Task<HttpResponseMessage> WaitForCancellationAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            entered.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
        using var provider = CreateProvider(WaitForCancellationAsync,
            acquireToken: duringTokenAcquisition ? WaitForCancellationAsync : null);
        using var scope = provider.CreateScope();
        using var cancellation = new CancellationTokenSource();
        var repository = Substitute.For<IItemRepository>();
        var unitOfWork = Substitute.For<IUnityOfWork>();
        var gitHub = scope.ServiceProvider.GetRequiredService<IGitHubService>();
        var pending = TransactionalCommandHandler.Create(unitOfWork,
                postCommit => new CreateItemCommandHandler(repository, postCommit, gitHub))
            .Handle(new CreateItemCommand("Apple", null), cancellation.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));

        cancellation.Cancel();

        var exception = await Assert.ThrowsAsync<ApiRequestException>(() => pending);
        Assert.IsAssignableFrom<OperationCanceledException>(exception.InnerException);
        await repository.DidNotReceive().AddAsync(Arg.Any<Item>(), Arg.Any<CancellationToken>());
        await unitOfWork.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AddInfrastructure_RegistersLiveGitHubEvenWhenUseFakeIsTrue()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["UseFake"] = "true",
            ["ConnectionStrings:Default"] = "Server=localhost;Database=egma;",
            ["Redis:Enabled"] = "false",
            ["Redis:ConnectionString"] = "localhost:6379,abortConnect=false"
        });
        builder.Configuration.AddInMemoryCollection(GitHubConfiguration());
        builder.Services.AddMemoryCache();
        builder.AddInfrastructure(builder.Configuration);
        var requests = new List<string>();
        var tokenRequests = 0;
        builder.Services.ConfigureAll<HttpClientFactoryOptions>(options =>
            options.HttpMessageHandlerBuilderActions.Add(handlerBuilder =>
                handlerBuilder.PrimaryHandler = new StubGitHubHandler((request, _) =>
                {
                    if (request.RequestUri!.AbsoluteUri == "https://identity.example/token")
                    {
                        tokenRequests++;
                        return Task.FromResult(TokenResponse());
                    }
                    Assert.Equal("github-test-access-token", request.Headers.Authorization!.Parameter);
                    requests.Add(request.RequestUri!.AbsoluteUri);
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
                })));
        using var provider = builder.Services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IGitHubService>().TryGetRepositoryAsync(CancellationToken.None);

        Assert.Equal(ReferentialUrls, requests);
        Assert.Equal(1, tokenRequests);
    }

    [Fact]
    public async Task Create_DoesNotHideCommitFailureWhenGitHubIsUnavailable()
    {
        using var provider = CreateProvider((_, _) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        using var scope = provider.CreateScope();
        var repository = Substitute.For<IItemRepository>();
        var unitOfWork = Substitute.For<IUnityOfWork>();
        var commitError = Error.Failure("Store.Unavailable", "The item could not be committed.");
        unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns((ErrorOr<int>)commitError);
        var gitHub = scope.ServiceProvider.GetRequiredService<IGitHubService>();

        var result = await TransactionalCommandHandler.Create(unitOfWork,
                postCommit => new CreateItemCommandHandler(repository, postCommit, gitHub))
            .Handle(new CreateItemCommand("Apple", null), CancellationToken.None);

        Assert.True(result.IsError);
        Assert.Equal(commitError, result.FirstError);
        await repository.Received(1).AddAsync(Arg.Any<Item>(), Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GitHub_UsesClientCredentialsTokenAndReusesItAcrossCalls()
    {
        var events = new List<string>();
        using var provider = CreateProvider((request, _) =>
        {
            events.Add("github");
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Equal("github-test-access-token", request.Headers.Authorization.Parameter);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }, acquireToken: async (request, cancellationToken) =>
        {
            events.Add("token");
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("https://identity.example/token", request.RequestUri!.AbsoluteUri);
            Assert.Null(request.Headers.Authorization);
            var form = (await request.Content!.ReadAsStringAsync(cancellationToken)).Split('&')
                .Select(pair => pair.Split('=', 2))
                .ToDictionary(pair => WebUtility.UrlDecode(pair[0]), pair => WebUtility.UrlDecode(pair[1]));
            Assert.Equal("client_credentials", form["grant_type"]);
            Assert.Equal("github-test-client", form["client_id"]);
            Assert.Equal("github-test-secret", form["client_secret"]);
            Assert.Equal("partner.read", form["scope"]);
            Assert.False(form.ContainsKey("username"));
            Assert.False(form.ContainsKey("password"));
            return TokenResponse();
        });
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();

        await firstScope.ServiceProvider.GetRequiredService<IGitHubService>().TryGetRepositoryAsync(CancellationToken.None);
        await secondScope.ServiceProvider.GetRequiredService<IGitHubService>().TryGetRepositoryAsync(CancellationToken.None);

        Assert.Equal(new[] { "token" }.Concat(Enumerable.Repeat("github", 2 * ReferentialUrls.Length)), events);
    }

    [Theory]
    [InlineData("http")]
    [InlineData("network")]
    [InlineData("timeout")]
    [InlineData("invalid-json")]
    [InlineData("client-timeout")]
    public async Task Create_StillCommitsWhenOAuth2TokenAcquisitionFails(string failure)
    {
        var requests = 0;
        var tokenRequests = 0;
        var logger = Substitute.For<ILogger>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        using var provider = CreateProvider((_, _) =>
        {
            requests++;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }, logger, acquireToken: (_, cancellationToken) =>
        {
            tokenRequests++;
            if (failure == "network")
                throw new HttpRequestException("sensitive-network-details");
            if (failure == "timeout")
                throw new TaskCanceledException("sensitive-timeout-details");
            if (failure == "client-timeout")
                return WaitForTimeoutAsync(cancellationToken);
            return Task.FromResult(new HttpResponseMessage(
                failure == "http" ? HttpStatusCode.Unauthorized : HttpStatusCode.OK)
            {
                Content = new StringContent("sensitive-invalid-response")
            });
        });
        using var scope = provider.CreateScope();
        var repository = Substitute.For<IItemRepository>();
        var unitOfWork = Substitute.For<IUnityOfWork>();
        unitOfWork.CommitAsync(Arg.Any<CancellationToken>()).Returns(ErrorOrFactory.From(1));
        var gitHub = scope.ServiceProvider.GetRequiredService<IGitHubService>();
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(6));

        var result = await TransactionalCommandHandler.Create(unitOfWork,
                postCommit => new CreateItemCommandHandler(repository, postCommit, gitHub))
            .Handle(new CreateItemCommand("Apple", null), cancellation.Token);

        Assert.False(result.IsError);
        Assert.Equal("Apple", result.Value.Name);
        Assert.Equal(1, tokenRequests);
        Assert.Equal(0, requests);
        await repository.Received(1).AddAsync(Arg.Any<Item>(), Arg.Any<CancellationToken>());
        await unitOfWork.Received(1).CommitAsync(Arg.Any<CancellationToken>());
        var warnings = logger.ReceivedCalls().Where(call => call.GetMethodInfo().Name == "Log"
                && Equals(call.GetArguments()[0], LogLevel.Warning))
            .Select(call => call.GetArguments()[2]?.ToString()).ToArray();
        Assert.NotEmpty(warnings);
        Assert.All(warnings, message => Assert.DoesNotContain("sensitive", message));
    }

    private static ServiceProvider CreateProvider(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send,
        ILogger? logger = null,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? acquireToken = null)
    {
        var services = new ServiceCollection();
        services.AddMemoryCache();
        if (logger is not null)
        {
            var factory = Substitute.For<ILoggerFactory>();
            factory.CreateLogger(Arg.Any<string>()).Returns(logger);
            services.AddSingleton(factory);
        }
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(GitHubConfiguration())
            .Build().GetSection("ExternalServices:GitHub");
        services.AddGitHubService(configuration)
            .ConfigurePrimaryHttpMessageHandler(() => new StubGitHubHandler(send));
        services.AddHttpClient("githubApi")
            .ConfigurePrimaryHttpMessageHandler(() => new StubGitHubHandler(
                acquireToken ?? ((_, _) => Task.FromResult(TokenResponse()))));
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private static Dictionary<string, string?> GitHubConfiguration() => new()
    {
        ["ExternalServices:GitHub:BaseUrl"] = "https://api.github.com",
        ["ExternalServices:GitHub:Timeout"] = "00:00:03",
        ["ExternalServices:GitHub:OAuth2:httpClientName"] = "githubApi",
        ["ExternalServices:GitHub:OAuth2:tokenUrl"] = "https://identity.example/token",
        ["ExternalServices:GitHub:OAuth2:grant_type"] = "client_credentials",
        ["ExternalServices:GitHub:OAuth2:clientId"] = "github-test-client",
        ["ExternalServices:GitHub:OAuth2:clientSecret"] = "github-test-secret",
        ["ExternalServices:GitHub:OAuth2:scope"] = "partner.read"
    };

    private static HttpResponseMessage TokenResponse() => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new { access_token = "github-test-access-token", expires_in = 60 })
    };

    private static async Task<HttpResponseMessage> WaitForTimeoutAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        return new HttpResponseMessage(HttpStatusCode.OK);
    }
}

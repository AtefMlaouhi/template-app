using System.Net;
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
    [Theory]
    [InlineData("success")]
    [InlineData("unavailable")]
    [InlineData("rate-limited")]
    [InlineData("network")]
    [InlineData("timeout")]
    [InlineData("client-timeout")]
    public async Task Create_CallsPublicGitHubBeforeAddingItem_AndCommitsRegardlessOfGitHubOutcome(string outcome)
    {
        var events = new List<string>();
        var logger = Substitute.For<ILogger>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        using var provider = CreateProvider((request, cancellationToken) =>
        {
            events.Add("github");
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("https://api.github.com/repos/dotnet/runtime", request.RequestUri!.AbsoluteUri);
            Assert.Null(request.Content);
            Assert.Null(request.Headers.Authorization);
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
            }) { Content = new StringContent("sensitive-response-body") });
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
        Assert.Equal(new[] { "github", "add", "commit" }, events);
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
            Assert.Contains(warnings, message => message!.Contains("Item creation will continue.", StringComparison.Ordinal));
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
    public async Task GitHubService_LogsDirectTransportAndTimeoutFailuresWithoutThrowing(bool timeout)
    {
        var api = Substitute.For<IGitHubApi>();
        api.GetRepositoryAsync(Arg.Any<CancellationToken>()).Returns(Task.FromException<HttpResponseMessage>(
            timeout ? new TaskCanceledException("sensitive-timeout") : new HttpRequestException("sensitive-network")));
        var logger = Substitute.For<ILogger>();
        logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        using var provider = CreateProvider((_, _) => throw new InvalidOperationException("The substituted API should be used."),
            logger, api);
        using var scope = provider.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IGitHubService>().TryGetRepositoryAsync(CancellationToken.None);

        Assert.Contains(logger.ReceivedCalls(), call => call.GetMethodInfo().Name == "Log"
            && Equals(call.GetArguments()[0], LogLevel.Warning));
    }

    [Fact]
    public async Task Create_DoesNotSwallowCallerCancellationDuringGitHubRequest()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var provider = CreateProvider(async (_, cancellationToken) =>
        {
            entered.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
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
            ["ExternalServices:GitHub:BaseUrl"] = "https://api.github.com",
            ["ConnectionStrings:Default"] = "Server=localhost;Database=egma;",
            ["Redis:Enabled"] = "false",
            ["Redis:ConnectionString"] = "localhost:6379,abortConnect=false"
        });
        builder.AddInfrastructure(builder.Configuration);
        var requests = 0;
        builder.Services.ConfigureAll<HttpClientFactoryOptions>(options =>
            options.HttpMessageHandlerBuilderActions.Add(handlerBuilder =>
                handlerBuilder.PrimaryHandler = new StubGitHubHandler((request, _) =>
                {
                    Assert.Equal("https://api.github.com/repos/dotnet/runtime", request.RequestUri!.AbsoluteUri);
                    requests++;
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
                })));
        using var provider = builder.Services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        await scope.ServiceProvider.GetRequiredService<IGitHubService>().TryGetRepositoryAsync(CancellationToken.None);

        Assert.Equal(1, requests);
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

    private static ServiceProvider CreateProvider(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send,
        ILogger? logger = null,
        IGitHubApi? api = null)
    {
        var services = new ServiceCollection();
        if (logger is not null)
        {
            var factory = Substitute.For<ILoggerFactory>();
            factory.CreateLogger(Arg.Any<string>()).Returns(logger);
            services.AddSingleton(factory);
        }
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ExternalServices:GitHub:BaseUrl"] = "https://api.github.com"
        }).Build().GetSection("ExternalServices:GitHub");
        services.AddGitHubService(configuration)
            .ConfigurePrimaryHttpMessageHandler(() => new StubGitHubHandler(send));
        if (api is not null)
            services.AddSingleton(api);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private static async Task<HttpResponseMessage> WaitForTimeoutAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        return new HttpResponseMessage(HttpStatusCode.OK);
    }
}

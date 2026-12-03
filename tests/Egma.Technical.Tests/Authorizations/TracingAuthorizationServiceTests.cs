using System.Diagnostics;
using System.Security.Claims;
using Egma.Technical.Authorizations;
using Egma.Technical.Configurations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace Egma.Technical.Tests.Authorizations;

[Collection(nameof(TracingAuthorizationCollection))]
public class TracingAuthorizationServiceTests
{
    [Theory]
    [InlineData(true, true, "granted")]
    [InlineData(false, true, "denied")]
    [InlineData(false, false, "unauthenticated")]
    public async Task AuthorizeAsync_RecordsOutcomeAndReturnsInnerResult(bool succeeded, bool authenticated, string expectedOutcome)
    {
        var inner = Substitute.For<IAuthorizationService>();
        var result = succeeded ? AuthorizationResult.Success() : AuthorizationResult.Failed();
        inner.AuthorizeAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<object?>(), "reader").Returns(result);
        var service = new TracingAuthorizationService(inner);
        var principal = new ClaimsPrincipal(authenticated
            ? new ClaimsIdentity([new Claim(AuthClaimTypes.UserId, "user-1")], "test")
            : new ClaimsIdentity());
        var context = new DefaultHttpContext();
        context.Request.Path = "/items";
        using var parent = new Activity("test-parent").Start();
        var traceId = parent.TraceId;
        Activity? span = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == AuthorizationTelemetry.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == traceId && activity.OperationName == "authorize")
                    span = activity;
            }
        };
        ActivitySource.AddActivityListener(listener);

        var actual = await service.AuthorizeAsync(principal, context, "reader");

        Assert.Same(result, actual);
        Assert.NotNull(span);
        Assert.Equal(expectedOutcome, span.GetTagItem("auth.outcome"));
        Assert.Equal("reader", span.GetTagItem("authz.policies"));
        Assert.Equal("/items", span.GetTagItem("http.route"));
        Assert.Equal(succeeded ? ActivityStatusCode.Unset : ActivityStatusCode.Error, span.Status);
        if (authenticated)
            Assert.Equal("user-1", span.GetTagItem("enduser.id"));
        await inner.Received(1).AuthorizeAsync(principal, context, "reader");
    }

    [Fact]
    public async Task AuthorizeAsync_RecordsEndpointPoliciesAndRequirementDescriptions()
    {
        var inner = Substitute.For<IAuthorizationService>();
        inner.AuthorizeAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<object?>(), Arg.Any<IEnumerable<IAuthorizationRequirement>>())
            .Returns(AuthorizationResult.Success());
        var service = new TracingAuthorizationService(inner);
        var context = new DefaultHttpContext();
        context.SetEndpoint(new RouteEndpoint(_ => Task.CompletedTask, RoutePatternFactory.Parse("/items/{id}"), 0,
            new EndpointMetadataCollection(new AuthorizeAttribute { Policy = "reader" }, new AuthorizeAttribute { Roles = "admin" }), "test"));
        IAuthorizationRequirement[] requirements = [new DenyAnonymousAuthorizationRequirement(), new RolesAuthorizationRequirement(["admin", "user"])];
        using var parent = new Activity("test-parent").Start();
        var traceId = parent.TraceId;
        Activity? span = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == AuthorizationTelemetry.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == traceId && activity.OperationName == "authorize")
                    span = activity;
            }
        };
        ActivitySource.AddActivityListener(listener);

        var result = await service.AuthorizeAsync(new ClaimsPrincipal(), context, requirements);

        Assert.True(result.Succeeded);
        Assert.NotNull(span);
        Assert.Equal("reader,roles:admin", span.GetTagItem("authz.policies"));
        Assert.Equal("authenticated; roles:admin|user", span.GetTagItem("authz.requirements"));
        Assert.Equal("/items/{id}", span.GetTagItem("http.route"));
    }

    [Fact]
    public async Task AuthorizeAsync_RecordsFailedRequirementsAndDefaultPolicy()
    {
        var inner = Substitute.For<IAuthorizationService>();
        IAuthorizationRequirement[] failedRequirements = [new ClaimsAuthorizationRequirement("scope", ["read"]), new NameAuthorizationRequirement("alice")];
        var result = AuthorizationResult.Failed(AuthorizationFailure.Failed(failedRequirements));
        inner.AuthorizeAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<object?>(), Arg.Any<IEnumerable<IAuthorizationRequirement>>())
            .Returns(result);
        var service = new TracingAuthorizationService(inner);
        var context = new DefaultHttpContext();
        context.SetEndpoint(new Endpoint(_ => Task.CompletedTask,
            new EndpointMetadataCollection(new AuthorizeAttribute()), "test"));
        using var parent = new Activity("test-parent").Start();
        var traceId = parent.TraceId;
        Activity? span = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == AuthorizationTelemetry.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == traceId && activity.OperationName == "authorize")
                    span = activity;
            }
        };
        ActivitySource.AddActivityListener(listener);

        var actual = await service.AuthorizeAsync(new ClaimsPrincipal(), context, failedRequirements.Where(_ => true));

        Assert.Same(result, actual);
        Assert.NotNull(span);
        Assert.Equal("(default)", span.GetTagItem("authz.policies"));
        Assert.Equal("claim:scope; name:alice", span.GetTagItem("authz.failed_requirements"));
        Assert.Equal(ActivityStatusCode.Error, span.Status);
    }

    [Fact]
    public async Task AuthorizeAsync_RecordsFailureReasonsWithoutEndpoint()
    {
        var inner = Substitute.For<IAuthorizationService>();
        var reason = new AuthorizationFailureReason(Substitute.For<IAuthorizationHandler>(), "role was revoked");
        var result = AuthorizationResult.Failed(AuthorizationFailure.Failed([reason]));
        inner.AuthorizeAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<object?>(), Arg.Any<IEnumerable<IAuthorizationRequirement>>())
            .Returns(result);
        var service = new TracingAuthorizationService(inner);
        using var parent = new Activity("test-parent").Start();
        var traceId = parent.TraceId;
        Activity? span = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == AuthorizationTelemetry.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == traceId && activity.OperationName == "authorize")
                    span = activity;
            }
        };
        ActivitySource.AddActivityListener(listener);

        var actual = await service.AuthorizeAsync(new ClaimsPrincipal(), null, Array.Empty<IAuthorizationRequirement>());
        Assert.Same(result, actual);
        Assert.NotNull(span);
        Assert.Equal("(fallback)", span.GetTagItem("authz.policies"));
        Assert.Equal("role was revoked", span.StatusDescription);
        Assert.Null(span.GetTagItem("authz.failed_requirements"));
    }

    [Fact]
    public async Task AuthorizeAsync_WithoutListener_ReturnsInnerDecision()
    {
        var inner = Substitute.For<IAuthorizationService>();
        var decision = AuthorizationResult.Success();
        inner.AuthorizeAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<object?>(), "reader").Returns(decision);
        var actual = await new TracingAuthorizationService(inner).AuthorizeAsync(new ClaimsPrincipal(), null, "reader");
        Assert.Same(decision, actual);
    }

    [Fact]
    public async Task AuthorizeAsync_WithoutEndpointPolicy_UsesFallbackAndDescribesCustomRequirement()
    {
        var inner = Substitute.For<IAuthorizationService>();
        inner.AuthorizeAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<object?>(), Arg.Any<IEnumerable<IAuthorizationRequirement>>())
            .Returns(AuthorizationResult.Success());
        var context = new DefaultHttpContext();
        context.SetEndpoint(new Endpoint(_ => Task.CompletedTask, EndpointMetadataCollection.Empty, "test"));
        using var parent = new Activity("test-parent").Start();
        var traceId = parent.TraceId;
        Activity? span = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == AuthorizationTelemetry.SourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == traceId && activity.OperationName == "authorize")
                    span = activity;
            }
        };
        ActivitySource.AddActivityListener(listener);

        await new TracingAuthorizationService(inner).AuthorizeAsync(new ClaimsPrincipal(), context, [new OperationAuthorizationRequirement()]);

        Assert.NotNull(span);
        Assert.Equal("(fallback)", span.GetTagItem("authz.policies"));
        Assert.Equal("OperationAuthorizationRequirement", span.GetTagItem("authz.requirements"));
    }
}

[CollectionDefinition(nameof(TracingAuthorizationCollection), DisableParallelization = true)]
public sealed class TracingAuthorizationCollection;

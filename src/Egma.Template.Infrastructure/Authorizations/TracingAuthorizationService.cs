using System.Diagnostics;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Egma.Template.Infrastructure.Authorizations;

/// <summary>
/// Decorates <see cref="IAuthorizationService"/>: every authorization decision (endpoints, Hangfire dashboard, explicit
/// checks) becomes an <c>authorize</c> span with the policies, the requirements, the result and the failure reasons.
/// </summary>
internal sealed class TracingAuthorizationService(IAuthorizationService inner) : IAuthorizationService
{
    private const string FallbackPolicy = "(fallback)";
    private const string DefaultPolicy = "(default)";

    public async Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, IEnumerable<IAuthorizationRequirement> requirements)
    {
        var requirementList = requirements as IReadOnlyCollection<IAuthorizationRequirement> ?? [.. requirements];
        return await TraceAsync(user, resource, PoliciesOf(resource), requirementList, () => inner.AuthorizeAsync(user, resource, requirementList));
    }

    public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, string policyName)
        => TraceAsync(user, resource, policyName, [], () => inner.AuthorizeAsync(user, resource, policyName));

    private static async Task<AuthorizationResult> TraceAsync(
        ClaimsPrincipal user, object? resource, string policies, IReadOnlyCollection<IAuthorizationRequirement> requirements,
        Func<Task<AuthorizationResult>> authorize)
    {
        using var activity = AuthorizationTelemetry.StartAuthorization();
        var started = Stopwatch.GetTimestamp();
        var result = await authorize();
        var outcome = result.Succeeded ? "granted" : user.Identity?.IsAuthenticated == true ? "denied" : "unauthenticated";
        AuthorizationTelemetry.RecordAuthorization(activity, policies, outcome, Stopwatch.GetElapsedTime(started).TotalMilliseconds);

        if (activity is null)
            return result;

        activity.SetTag(AuthorizationTelemetry.PoliciesTag, policies);
        activity.SetTag(AuthorizationTelemetry.OutcomeTag, outcome);
        if (resource is HttpContext httpContext)
            activity.SetTag(AuthorizationTelemetry.EndpointTag, (httpContext.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? httpContext.Request.Path.Value);
        if (requirements.Count > 0)
            activity.SetTag(AuthorizationTelemetry.RequirementsTag, string.Join("; ", requirements.Select(Describe)));
        AuthorizationTelemetry.SetUser(activity, user);

        if (!result.Succeeded)
        {
            var failed = result.Failure?.FailedRequirements.Select(Describe).ToArray() ?? [];
            var reasons = result.Failure?.FailureReasons.Select(reason => reason.Message).ToArray() ?? [];
            if (failed.Length > 0)
                activity.SetTag(AuthorizationTelemetry.FailedRequirementsTag, string.Join("; ", failed));
            activity.SetStatus(ActivityStatusCode.Error, reasons.Length > 0 ? string.Join("; ", reasons) : $"Access {outcome}");
        }

        return result;
    }

    /// <summary>Policy names declared on the endpoint (the requirements overload does not receive them).</summary>
    private static string PoliciesOf(object? resource)
    {
        if (resource is not HttpContext { } httpContext || httpContext.GetEndpoint() is not { } endpoint)
            return FallbackPolicy;

        var authorizeData = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();
        if (authorizeData.Count == 0)
            return FallbackPolicy;

        var names = authorizeData.Select(data => data.Policy ?? (data.Roles is { } roles ? $"roles:{roles}" : DefaultPolicy)).Distinct();
        return string.Join(",", names);
    }

    private static string Describe(IAuthorizationRequirement requirement) => requirement switch
    {
        RolesAuthorizationRequirement roles => $"roles:{string.Join("|", roles.AllowedRoles)}",
        DenyAnonymousAuthorizationRequirement => "authenticated",
        ClaimsAuthorizationRequirement claim => $"claim:{claim.ClaimType}",
        NameAuthorizationRequirement name => $"name:{name.RequiredName}",
        _ => requirement.GetType().Name
    };
}

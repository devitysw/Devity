using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Devity.Hosting;

/// <summary>
/// Checks, once the app runs, what the build cannot see: that the error and not-found pages of
/// <see cref="DevityDefaultsOptions"/> are endpoints a signed-out visitor can open (a fallback authorization policy
/// set in code would otherwise send them to the login page). Outside Development a problem makes /healthz unhealthy,
/// so a blue/green deploy with it never goes live. The build-time half is Devity.Sdk's DEVITY002/003.
/// </summary>
internal sealed class DevitySetupCheck(
    EndpointDataSource endpoints,
    IOptions<AuthorizationOptions> authorization,
    IHostEnvironment environment,
    DevityDefaultsState state) : IHealthCheck
{
    public const string Name = "devity-setup";

    private IReadOnlyList<string>? problems;

    public IReadOnlyList<string> Problems =>
        problems ??= FindProblems(endpoints.Endpoints, state.Options, authorization.Value.FallbackPolicy);

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (Problems.Count == 0)
        {
            return Task.FromResult(HealthCheckResult.Healthy());
        }

        var description = string.Join(" ", Problems);
        return Task.FromResult(environment.IsDevelopment()
            ? HealthCheckResult.Healthy("Not ready for production: " + description)
            : HealthCheckResult.Unhealthy(description));
    }

    internal static IReadOnlyList<string> FindProblems(
        IEnumerable<Endpoint> endpoints,
        DevityDefaultsOptions options,
        AuthorizationPolicy? fallbackPolicy)
    {
        var routes = endpoints.OfType<RouteEndpoint>().ToList();
        var result = new List<string>();
        Check(options.ErrorPath, "error page");
        Check(options.NotFoundPath, "not-found page");
        return result;

        void Check(string? path, string what)
        {
            if (path is null)
            {
                return;
            }

            var matches = routes.Where(e => SamePath(e.RoutePattern.RawText, path) && AnswersGet(e)).ToList();
            if (matches.Count == 0)
            {
                result.Add($"No endpoint answers the {what} {path}.");
                return;
            }

            if (!matches.Any(e => IsAnonymous(e, fallbackPolicy)))
            {
                result.Add($"The {what} {path} requires sign-in, so signed-out visitors get the login page instead: add [AllowAnonymous] to it.");
            }
        }
    }

    private static bool IsAnonymous(Endpoint endpoint, AuthorizationPolicy? fallbackPolicy)
    {
        if (endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            return true;
        }

        // Same rule as the authorization middleware: no authorization data means the fallback policy, if any.
        return endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Count == 0
            && !endpoint.Metadata.OfType<AuthorizationPolicy>().Any()
            && fallbackPolicy is null;
    }

    private static bool AnswersGet(Endpoint endpoint) =>
        endpoint.Metadata.GetMetadata<IHttpMethodMetadata>() is not { HttpMethods.Count: > 0 } methods
        || methods.HttpMethods.Contains(HttpMethods.Get, StringComparer.OrdinalIgnoreCase);

    private static bool SamePath(string? template, string path) =>
        string.Equals(template?.Trim('/'), path.Trim('/'), StringComparison.OrdinalIgnoreCase);
}

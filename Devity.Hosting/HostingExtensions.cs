using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Devity.Hosting;

public static class HostingExtensions
{
    /// <summary>The path a blue/green deploy checks before a new copy gets traffic.</summary>
    public const string HealthPath = "/healthz";

    private static readonly TimeSpan DatabaseTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Registers <see cref="LiveInstance"/>, <see cref="OwnServer"/> and a health check that the database of
    /// <typeparamref name="TContext"/> answers (within 5 seconds). Map the endpoint with
    /// <see cref="MapDevityHealthChecks"/>.
    /// </summary>
    public static IHealthChecksBuilder AddDevityHosting<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.AddSingleton<LiveInstance>();
        services.AddSingleton<OwnServer>();
        return services.AddHealthChecks().AddDevityDatabaseCheck<TContext>();
    }

    /// <summary>A health check that the database of <typeparamref name="TContext"/> answers. Uses
    /// <see cref="IDbContextFactory{TContext}"/> when registered, else the scoped context.</summary>
    public static IHealthChecksBuilder AddDevityDatabaseCheck<TContext>(this IHealthChecksBuilder builder)
        where TContext : DbContext
    {
        return builder.AddCheck<DatabaseHealthCheck<TContext>>("database", timeout: DatabaseTimeout);
    }

    /// <summary>
    /// Maps <see cref="HealthPath"/>: 200 "Healthy" or 503 "Unhealthy", anonymous and without rate limiting.
    /// It checks the process and the database only, never e-mail or other outside services, so their outage
    /// does not block a deploy. It answers only callers on the same machine (a 404 for everyone else): the
    /// Unix socket, loopback (also nginx on this host, after forwarded headers), or a trusted proxy that forwards no
    /// one, such as the container network's port relay for a check from the host. nginx's own allow-list matches the exact path
    /// only, and routing ignores case, so /HEALTHZ would otherwise get through.
    /// </summary>
    public static IEndpointConventionBuilder MapDevityHealthChecks(this IEndpointRouteBuilder endpoints)
    {
        var builder = endpoints.MapHealthChecks(HealthPath).AllowAnonymous().DisableRateLimiting();
        builder.Add(endpoint =>
        {
            var inner = endpoint.RequestDelegate!;
            endpoint.RequestDelegate = context =>
            {
                if (IsFromThisMachine(context))
                {
                    return inner(context);
                }

                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return Task.CompletedTask;
            };
        });
        return builder;
    }

    internal static bool IsFromThisMachine(HttpContext context)
    {
        // After UseForwardedHeaders this is the original client when a trusted proxy forwarded the request.
        var remote = context.Connection.RemoteIpAddress;
        if (remote is null || IPAddress.IsLoopback(remote))
        {
            return true;
        }

        // A trusted proxy that forwarded no one: the request is the proxy's own, e.g. the host checking a
        // container through its gateway. With a forwarded client, RemoteIpAddress above is that client.
        if (context.Request.Headers.ContainsKey("X-Forwarded-For") || context.Request.Headers.ContainsKey("X-Original-For"))
        {
            return false;
        }

        var forwarded = context.RequestServices.GetService<IOptions<ForwardedHeadersOptions>>()?.Value;
        if (forwarded is null)
        {
            return false;
        }

        if (remote.IsIPv4MappedToIPv6)
        {
            remote = remote.MapToIPv4();
        }

        return forwarded.KnownProxies.Contains(remote) || forwarded.KnownIPNetworks.Any(network => network.Contains(remote));
    }
}

public sealed class DatabaseHealthCheck<TContext>(IServiceProvider services) : IHealthCheck
    where TContext : DbContext
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        var factory = services.GetService<IDbContextFactory<TContext>>();
        bool canConnect;
        if (factory is not null)
        {
            await using var db = await factory.CreateDbContextAsync(cancellationToken);
            canConnect = await db.Database.CanConnectAsync(cancellationToken);
        }
        else
        {
            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<TContext>();
            canConnect = await db.Database.CanConnectAsync(cancellationToken);
        }

        return canConnect
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("The database does not answer.");
    }
}

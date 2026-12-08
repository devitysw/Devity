using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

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
    /// does not block a deploy. Keep it off the internet (Fleet's nginx answers it on localhost only).
    /// </summary>
    public static IEndpointConventionBuilder MapDevityHealthChecks(this IEndpointRouteBuilder endpoints)
    {
        return endpoints.MapHealthChecks(HealthPath).AllowAnonymous().DisableRateLimiting();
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

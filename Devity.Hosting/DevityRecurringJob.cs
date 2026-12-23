using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Devity.Hosting;

/// <summary>
/// A background job that runs every <see cref="Interval"/>, in the live copy only, never in two copies at once, in a
/// new DI scope per run. An exception is logged at Error (so Nexlo reports it) and the job goes on after the next
/// wait. Override <see cref="NextDelay"/> when the wait varies. Shutdown ends the wait between runs at once and is
/// passed to the run as its token.
/// <code>
/// public sealed class CleanupJob(IServiceProvider services) : DevityRecurringJob(services)
/// {
///     protected override TimeSpan Interval => TimeSpan.FromHours(1);
///
///     protected override async Task RunOnceAsync(IServiceProvider scoped, CancellationToken cancellationToken)
///     {
///         var db = scoped.GetRequiredService&lt;ApplicationDbContext&gt;();
///         …
///     }
/// }
///
/// builder.Services.AddDevityJob&lt;CleanupJob&gt;();
/// </code>
/// </summary>
public abstract class DevityRecurringJob : BackgroundService
{
    private readonly IServiceProvider services;
    private readonly TimeProvider timeProvider;
    private ILogger? logger;

    protected DevityRecurringJob(IServiceProvider services)
    {
        this.services = services;
        timeProvider = services.GetService<TimeProvider>() ?? TimeProvider.System;
    }

    /// <summary>The time between the end of one run and the start of the next, unless <see cref="NextDelay"/> is
    /// overridden.</summary>
    protected abstract TimeSpan Interval { get; }

    /// <summary>The job's name in logs and for its lock: the same in every copy. Default: the class name.</summary>
    protected virtual string Name => GetType().Name;

    /// <summary>The wait before the first run. Default: one <see cref="Interval"/>; zero runs it at startup.</summary>
    protected virtual TimeSpan InitialDelay => Interval;

    /// <summary>
    /// The wait before the next run, asked once after every run. Default: <see cref="Interval"/>. A negative wait
    /// counts as zero (the run is due); <see cref="Timeout.InfiniteTimeSpan"/> means no further run. If this throws,
    /// the exception is logged and the wait is <see cref="Interval"/>.
    /// <code>
    /// protected override TimeSpan NextDelay(Exception? failure) =>
    ///     failure is null ? Interval : TimeSpan.FromMinutes(5);
    /// </code>
    /// </summary>
    /// <param name="failure">The exception the run ended with; null when it succeeded.</param>
    protected virtual TimeSpan NextDelay(Exception? failure) => Interval;

    /// <summary>Run in every copy, live or not, and without the job lock (e.g. a cache warm-up).</summary>
    protected virtual bool RunWhenNotLive => false;

    protected ILogger Logger => logger ??= services.GetRequiredService<ILoggerFactory>().CreateLogger(GetType());

    /// <summary>One run. <paramref name="scoped"/> is a fresh scope that is disposed after the run.</summary>
    protected abstract Task RunOnceAsync(IServiceProvider scoped, CancellationToken cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var liveInstance = services.GetService<LiveInstance>();
        try
        {
            await Task.Delay(InitialDelay, timeProvider, stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                var failure = await RunGuardedAsync(liveInstance, stoppingToken);
                var delay = GetNextDelay(failure);
                if (failure is not null)
                {
                    Logger.LogError(failure, "The job {Job} failed; it runs again in {Interval}.", Name, delay);
                }

                await Task.Delay(delay, timeProvider, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }

    private TimeSpan GetNextDelay(Exception? failure)
    {
        try
        {
            var delay = NextDelay(failure);
            return delay < TimeSpan.Zero && delay != Timeout.InfiniteTimeSpan ? TimeSpan.Zero : delay;
        }
        catch (Exception exception)
        {
            var interval = Interval;
            Logger.LogError(
                exception, "The job {Job} could not choose its next wait; it runs again in {Interval}.", Name, interval);
            return interval;
        }
    }

    /// <summary>One run; returns the exception it failed with, or null.</summary>
    private async Task<Exception?> RunGuardedAsync(LiveInstance? liveInstance, CancellationToken stoppingToken)
    {
        try
        {
            if (RunWhenNotLive || liveInstance is null)
            {
                await RunInScopeAsync(stoppingToken);
                return null;
            }

            await using (await liveInstance.EnterJobAsync(Name, stoppingToken))
            {
                await RunInScopeAsync(stoppingToken);
            }

            return null;
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private async Task RunInScopeAsync(CancellationToken stoppingToken)
    {
        await using var scope = services.CreateAsyncScope();
        await RunOnceAsync(scope.ServiceProvider, stoppingToken);
    }
}

public static class DevityJobExtensions
{
    /// <summary>Registers a <see cref="DevityRecurringJob"/> as a hosted service.</summary>
    public static IServiceCollection AddDevityJob<TJob>(this IServiceCollection services)
        where TJob : DevityRecurringJob
    {
        return services.AddHostedService<TJob>();
    }
}

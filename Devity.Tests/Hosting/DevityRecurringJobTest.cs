using Devity.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Devity.Tests.Hosting;

public class DevityRecurringJobTest
{
    private sealed class Counter
    {
        public int Runs;
        public readonly List<int> ScopeIds = [];
    }

    private sealed class ScopeMarker
    {
        private static int next;
        public int Id { get; } = Interlocked.Increment(ref next);
    }

    private sealed class CountingJob(IServiceProvider services) : DevityRecurringJob(services)
    {
        protected override TimeSpan Interval => TimeSpan.FromMilliseconds(20);

        protected override TimeSpan InitialDelay => TimeSpan.Zero;

        protected override Task RunOnceAsync(IServiceProvider scoped, CancellationToken cancellationToken)
        {
            var counter = scoped.GetRequiredService<Counter>();
            lock (counter)
            {
                counter.Runs++;
                counter.ScopeIds.Add(scoped.GetRequiredService<ScopeMarker>().Id);
                if (counter.Runs == 1)
                {
                    throw new InvalidOperationException("first run fails");
                }
            }

            return Task.CompletedTask;
        }
    }

    private sealed class ListLogger : ILogger, ILoggerProvider
    {
        public readonly List<(LogLevel Level, Exception? Exception)> Entries = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (Entries)
            {
                Entries.Add((logLevel, exception));
            }
        }

        public ILogger CreateLogger(string categoryName) => this;

        public void Dispose()
        {
        }
    }

    [Test]
    public async Task RunsAgainAfterAFailure_InANewScopeEachTime_AndStopsOnShutdown()
    {
        var logger = new ListLogger();
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(logger));
        services.AddSingleton<Counter>();
        services.AddScoped<ScopeMarker>();
        services.AddSingleton(new LiveInstance(null, null));
        services.AddDevityJob<CountingJob>();
        await using var provider = services.BuildServiceProvider();
        var job = provider.GetServices<Microsoft.Extensions.Hosting.IHostedService>().OfType<CountingJob>().Single();
        var counter = provider.GetRequiredService<Counter>();

        await job.StartAsync(CancellationToken.None);
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (Volatile.Read(ref counter.Runs) < 3 && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10);
        }

        var stop = job.StopAsync(CancellationToken.None);
        Assert.That(await Task.WhenAny(stop, Task.Delay(2000)), Is.SameAs(stop), "stops at once");

        Assert.That(counter.Runs, Is.GreaterThanOrEqualTo(3));
        Assert.That(counter.ScopeIds.Distinct().Count(), Is.EqualTo(counter.ScopeIds.Count));
        Assert.That(logger.Entries.Count(e => e.Level == LogLevel.Error && e.Exception is InvalidOperationException), Is.EqualTo(1));
    }
}

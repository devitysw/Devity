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
        public readonly List<(LogLevel Level, Exception? Exception, string Message)> Entries = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (Entries)
            {
                Entries.Add((logLevel, exception, formatter(state, exception)));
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

    /// <summary>Records the waits of a job and ends each at once, up to <paramref name="count"/>; the last one
    /// never ends, so a test sees exactly that many.</summary>
    private sealed class RecordedWaits(int count) : TimeProvider
    {
        private readonly List<TimeSpan> waits = [];
        private readonly TaskCompletionSource<TimeSpan[]> all = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<TimeSpan[]> All => all.Task.WaitAsync(TimeSpan.FromSeconds(10));

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            lock (waits)
            {
                waits.Add(dueTime);
                if (waits.Count < count)
                {
                    return System.CreateTimer(callback, state, TimeSpan.Zero, Timeout.InfiniteTimeSpan);
                }

                all.TrySetResult([.. waits]);
                return System.CreateTimer(callback, state, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private static readonly TimeSpan Day = TimeSpan.FromDays(1);
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);

    /// <summary>Fails in the runs listed in <paramref name="failingRuns"/> (the first run is 1).</summary>
    private class DailyJob(IServiceProvider services, params int[] failingRuns) : DevityRecurringJob(services)
    {
        protected int Run { get; private set; }

        protected override string Name => "daily";

        protected override TimeSpan Interval => Day;

        protected override Task RunOnceAsync(IServiceProvider scoped, CancellationToken cancellationToken)
        {
            Run++;
            return failingRuns.Contains(Run)
                ? throw new InvalidOperationException($"run {Run} fails")
                : Task.CompletedTask;
        }
    }

    private sealed class VaryingJob(
        IServiceProvider services, Func<int, Exception?, TimeSpan> nextDelay, params int[] failingRuns)
        : DailyJob(services, failingRuns)
    {
        protected override TimeSpan NextDelay(Exception? failure) => nextDelay(Run, failure);
    }

    /// <summary>The first <paramref name="count"/> waits of a job, the one before its first run included, and the
    /// errors it logged.</summary>
    private static async Task<(TimeSpan[] Waits, string[] Errors)> RecordAsync(
        int count, Func<IServiceProvider, DevityRecurringJob> create)
    {
        var logger = new ListLogger();
        var waits = new RecordedWaits(count);
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddProvider(logger));
        services.AddSingleton<TimeProvider>(waits);
        await using var provider = services.BuildServiceProvider();
        using var job = create(provider);

        await job.StartAsync(CancellationToken.None);
        var recorded = await waits.All;
        await job.StopAsync(CancellationToken.None);
        return (recorded, [.. logger.Entries.Where(e => e.Level == LogLevel.Error).Select(e => e.Message)]);
    }

    [Test]
    public async Task WaitsOneInterval_ByDefault_AfterASuccessAndAFailure()
    {
        var (waits, errors) = await RecordAsync(4, services => new DailyJob(services, failingRuns: 2));

        Assert.That(waits, Is.EqualTo(new[] { Day, Day, Day, Day }));
        Assert.That(errors, Is.EqualTo(new[] { "The job daily failed; it runs again in 1.00:00:00." }));
    }

    [Test]
    public async Task NextDelay_ChoosesTheWaitAfterEachRun()
    {
        var (waits, errors) = await RecordAsync(4, services => new VaryingJob(services, (run, _) => run * Hour));

        Assert.That(waits, Is.EqualTo(new[] { Day, Hour, 2 * Hour, 3 * Hour }));
        Assert.That(errors, Is.Empty);
    }

    [Test]
    public async Task NextDelay_GetsTheFailure_AndTheLogShowsTheActualWait()
    {
        var (waits, errors) = await RecordAsync(
            4,
            services => new VaryingJob(services, (_, failure) => failure is null ? Day : Hour, failingRuns: 2));

        Assert.That(waits, Is.EqualTo(new[] { Day, Day, Hour, Day }));
        Assert.That(errors, Is.EqualTo(new[] { "The job daily failed; it runs again in 01:00:00." }));
    }

    [Test]
    public async Task NextDelay_Negative_RunsAgainAtOnce()
    {
        // A zero wait needs no timer, so it is not among the recorded ones.
        var (waits, errors) = await RecordAsync(
            2,
            services => new VaryingJob(services, (run, _) => run == 1 ? -Hour : 2 * Hour, failingRuns: 1));

        Assert.That(waits, Is.EqualTo(new[] { Day, 2 * Hour }));
        Assert.That(errors, Is.EqualTo(new[] { "The job daily failed; it runs again in 00:00:00." }));
    }

    [Test]
    public async Task NextDelay_Throws_WaitsOneInterval()
    {
        var (waits, errors) = await RecordAsync(
            3,
            services => new VaryingJob(services, (run, _) => run == 1 ? throw new FormatException() : Hour));

        Assert.That(waits, Is.EqualTo(new[] { Day, Day, Hour }));
        Assert.That(
            errors,
            Is.EqualTo(new[] { "The job daily could not choose its next wait; it runs again in 1.00:00:00." }));
    }

    /// <summary>Reports each run's start and holds the run until the test lets it end.</summary>
    private sealed class HeldJob(IServiceProvider services) : DevityRecurringJob(services)
    {
        private int runs;

        public int Runs => Volatile.Read(ref runs);

        public SemaphoreSlim Started { get; } = new(0);

        public SemaphoreSlim MayEnd { get; } = new(0);

        protected override TimeSpan Interval => Day;

        protected override TimeSpan InitialDelay => TimeSpan.Zero;

        protected override TimeSpan NextDelay(Exception? failure) => TimeSpan.FromMilliseconds(1);

        protected override async Task RunOnceAsync(IServiceProvider scoped, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref runs);
            Started.Release();
            await MayEnd.WaitAsync(cancellationToken);
        }
    }

    [Test]
    public async Task ManagedCopies_RunInTheLiveCopyOnly_AndNeverInBothAtOnce()
    {
        if (!OperatingSystem.IsLinux())
        {
            Assert.Ignore("Symlinks need developer mode on Windows; CI runs on Linux.");
        }

        var directory = Directory.CreateTempSubdirectory("devity-hosting-");
        try
        {
            var live = Path.Combine(directory.FullName, "app.sock");
            Directory.CreateDirectory(Path.Combine(directory.FullName, "app"));
            File.CreateSymbolicLink(live, "app/blue.sock");
            await using var blueServices = CopyServices("blue");
            await using var greenServices = CopyServices("green");
            using var blue = new HeldJob(blueServices);
            using var green = new HeldJob(greenServices);
            var timeout = TimeSpan.FromSeconds(10);
            // Many polls of LiveInstance and many of the job's waits.
            var aWhile = TimeSpan.FromMilliseconds(300);

            await blue.StartAsync(CancellationToken.None);
            await green.StartAsync(CancellationToken.None);
            Assert.That(await blue.Started.WaitAsync(timeout), Is.True, "the live copy runs");
            blue.MayEnd.Release();
            Assert.That(await blue.Started.WaitAsync(timeout), Is.True, "the live copy runs again");
            Assert.That(await green.Started.WaitAsync(aWhile), Is.False, "the other copy does not run");

            // Traffic moves while blue's second run is under way.
            File.Delete(live);
            File.CreateSymbolicLink(live, "app/green.sock");
            Assert.That(await green.Started.WaitAsync(aWhile), Is.False, "the new live copy waits for the old one's run");

            blue.MayEnd.Release();
            Assert.That(await green.Started.WaitAsync(timeout), Is.True, "then the new live copy runs");
            green.MayEnd.Release();
            Assert.That(await green.Started.WaitAsync(timeout), Is.True, "and runs again");
            Assert.That(await blue.Started.WaitAsync(aWhile), Is.False, "the old copy starts no further run");
            Assert.That((blue.Runs, green.Runs), Is.EqualTo((2, 2)));

            await blue.StopAsync(CancellationToken.None).WaitAsync(timeout);
            await green.StopAsync(CancellationToken.None).WaitAsync(timeout);

            ServiceProvider CopyServices(string colour) => new ServiceCollection()
                .AddLogging()
                .AddSingleton(new LiveInstance(
                    Path.Combine(directory.FullName, "app", $"{colour}.sock"),
                    live,
                    pollInterval: TimeSpan.FromMilliseconds(20)))
                .BuildServiceProvider();
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}

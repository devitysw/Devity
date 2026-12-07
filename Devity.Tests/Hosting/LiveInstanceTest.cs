using Devity.Hosting;

namespace Devity.Tests.Hosting;

public class LiveInstanceTest
{
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(20);

    private DirectoryInfo directory = null!;

    [SetUp]
    public void CreateDirectory() => directory = Directory.CreateTempSubdirectory("devity-hosting-");

    [TearDown]
    public void DeleteDirectory() => directory.Delete(recursive: true);

    [Test]
    public void IsLive_WithoutFleetVariables()
    {
        Assert.That(new LiveInstance(null, null).IsLive, Is.True);
        Assert.That(new LiveInstance("", "/run/fleet-apps/app.sock").IsLive, Is.True);
        Assert.That(new LiveInstance(null, null).IsManaged, Is.False);
    }

    // Fleet writes the live link relative to its directory.
    [TestCase("/run/fleet-apps/app.sock", "app/blue.sock", "/run/fleet-apps/app/blue.sock", true)]
    [TestCase("/run/fleet-apps/app.sock", "app/green.sock", "/run/fleet-apps/app/blue.sock", false)]
    [TestCase("/run/fleet-apps/app.sock", "/run/fleet-apps/app/blue.sock", "/run/fleet-apps/app/blue.sock", true)]
    [TestCase("/run/fleet-apps/app.sock", "./app/../app/blue.sock", "/run/fleet-apps/app/blue.sock", true)]
    [TestCase("/run/fleet-apps/app.sock", null, "/run/fleet-apps/app/blue.sock", false)]
    [TestCase("/run/fleet-apps/app.sock", "", "/run/fleet-apps/app/blue.sock", false)]
    public void PointsAt(string link, string? linkTarget, string instanceSocket, bool expected)
    {
        Assert.That(LiveInstance.PointsAt(link, linkTarget, instanceSocket), Is.EqualTo(expected));
    }

    [Test]
    public void IsLive_FollowsTheSymlink()
    {
        if (!OperatingSystem.IsLinux())
        {
            Assert.Ignore("Symlinks need developer mode on Windows; CI runs on Linux.");
        }

        var (live, blue, green) = Sockets();
        File.CreateSymbolicLink(live, "app/blue.sock");

        Assert.That(new LiveInstance(blue, live).IsLive, Is.True);
        Assert.That(new LiveInstance(green, live).IsLive, Is.False);
        Assert.That(new LiveInstance(blue, Path.Combine(directory.FullName, "missing.sock")).IsLive, Is.False);
    }

    [Test]
    public async Task WaitUntilLiveAsync_WaitsWhileNotLive()
    {
        var instance = new LiveInstance("/run/fleet-apps/app/green.sock", "/nonexistent/app.sock", pollInterval: Poll);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        Assert.That(
            async () => await instance.WaitUntilLiveAsync(cancellation.Token),
            Throws.InstanceOf<OperationCanceledException>());
    }

    [Test]
    public async Task EnterJobAsync_WithoutFleetVariables_DoesNotWait()
    {
        var instance = new LiveInstance(null, null);

        await using (await instance.EnterJobAsync("job", CancellationToken.None))
        await using (await instance.EnterJobAsync("job", CancellationToken.None))
        {
            Assert.Pass();
        }
    }

    [Test]
    public async Task EnterJobAsync_WaitsForTheOtherCopysRun()
    {
        // Two live "copies" sharing a lock directory (IsLive is true without a live link to compare).
        var old = Copy(live: true);
        var current = Copy(live: true);

        var oldRun = await old.EnterJobAsync("sender", CancellationToken.None);
        var newRun = current.EnterJobAsync("sender", CancellationToken.None);
        await Task.Delay(200);
        Assert.That(newRun.IsCompleted, Is.False, "the new copy must wait for the old copy's run");

        await oldRun.DisposeAsync();
        await using var lease = await newRun.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Test]
    public async Task EnterJobAsync_OtherJobsDoNotWait()
    {
        var copy = Copy(live: true);

        await using var sender = await copy.EnterJobAsync("sender", CancellationToken.None);
        await using var cleanup = await copy.EnterJobAsync("cleanup", CancellationToken.None)
            .WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Test]
    public void EnterJobAsync_NotLive_NeverStarts()
    {
        var copy = Copy(live: false);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        Assert.That(
            async () => await copy.EnterJobAsync("sender", cancellation.Token),
            Throws.InstanceOf<OperationCanceledException>());
    }

    [TestCase("")]
    [TestCase("../escape")]
    [TestCase("a/b")]
    public void EnterJobAsync_RejectsUnsafeNames(string job)
    {
        Assert.That(
            async () => await new LiveInstance(null, null).EnterJobAsync(job, CancellationToken.None),
            Throws.ArgumentException);
    }

    private (string Live, string Blue, string Green) Sockets()
    {
        var apps = directory.FullName;
        Directory.CreateDirectory(Path.Combine(apps, "app"));
        return (Path.Combine(apps, "app.sock"), Path.Combine(apps, "app", "blue.sock"), Path.Combine(apps, "app", "green.sock"));
    }

    /// <summary>A managed copy whose lock directory is the test's. Live: no live link given, so the
    /// copy counts as unmanaged for IsLive but still takes real file locks.</summary>
    private LiveInstance Copy(bool live)
    {
        var lockDirectory = directory.FullName;
        return live
            ? new LiveInstance(null, null, lockDirectory, Poll)
            : new LiveInstance(Path.Combine(lockDirectory, "green.sock"), Path.Combine(lockDirectory, "missing.sock"), lockDirectory, Poll);
    }
}

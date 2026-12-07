using System.Text.RegularExpressions;

namespace Devity.Hosting;

/// <summary>
/// Whether this process is the live copy of the app, and a lock that keeps a background job from running
/// in two copies at once.
/// <para>
/// During a blue/green deploy (Fleet, <c>hosts/vps/dotnet-apps.nix</c>) two copies of an app run for a
/// while: the new one starts and migrates while the old one still serves, then traffic moves over and the
/// old one drains before it stops. Fleet tells each copy its own socket (<c>FLEET_INSTANCE_SOCKET</c>) and
/// the symlink nginx proxies to (<c>FLEET_LIVE_SOCKET</c>): a copy is live while that symlink points at its
/// socket. Without those variables (local runs, tests, other hosting) the process is always live and the
/// job lock does nothing.
/// </para>
/// </summary>
public sealed partial class LiveInstance
{
    public const string InstanceSocketVariable = "FLEET_INSTANCE_SOCKET";
    public const string LiveSocketVariable = "FLEET_LIVE_SOCKET";

    private readonly string? instanceSocket;
    private readonly string? liveSocket;
    private readonly string? lockDirectory;
    private readonly TimeSpan pollInterval;

    /// <summary>Reads <see cref="InstanceSocketVariable"/> and <see cref="LiveSocketVariable"/>. Job locks
    /// go next to the instance's socket (a directory only the app's copies share).</summary>
    public LiveInstance()
        : this(
            Environment.GetEnvironmentVariable(InstanceSocketVariable),
            Environment.GetEnvironmentVariable(LiveSocketVariable))
    {
    }

    /// <param name="instanceSocket">This copy's socket; null or empty: always live.</param>
    /// <param name="liveSocket">The symlink to the live copy's socket; null or empty: always live.</param>
    /// <param name="lockDirectory">Where job lock files go; default: the directory of
    /// <paramref name="instanceSocket"/>.</param>
    /// <param name="pollInterval">How often to check again while waiting; default 2 seconds.</param>
    public LiveInstance(
        string? instanceSocket,
        string? liveSocket,
        string? lockDirectory = null,
        TimeSpan? pollInterval = null)
    {
        this.instanceSocket = string.IsNullOrEmpty(instanceSocket) ? null : instanceSocket;
        this.liveSocket = string.IsNullOrEmpty(liveSocket) ? null : liveSocket;
        this.lockDirectory = lockDirectory
            ?? (this.instanceSocket is null ? null : Path.GetDirectoryName(this.instanceSocket));
        this.pollInterval = pollInterval ?? TimeSpan.FromSeconds(2);
    }

    /// <summary>Whether the app runs under a blue/green deploy at all.</summary>
    public bool IsManaged => instanceSocket is not null && liveSocket is not null;

    /// <summary>Whether this copy is the one that gets traffic.</summary>
    public bool IsLive
    {
        get
        {
            if (!IsManaged)
            {
                return true;
            }

            string? linkTarget;
            try
            {
                linkTarget = new FileInfo(liveSocket!).LinkTarget;
            }
            catch (IOException)
            {
                return false;
            }

            return PointsAt(liveSocket!, linkTarget, instanceSocket!);
        }
    }

    /// <summary>Returns once this copy is live.</summary>
    public async Task WaitUntilLiveAsync(CancellationToken cancellationToken)
    {
        while (!IsLive)
        {
            await Task.Delay(pollInterval, cancellationToken);
        }
    }

    /// <summary>
    /// Waits until this copy is live and no other copy is running <paramref name="job"/>, and holds the job's
    /// lock until the returned lease is disposed. Use it around one run of a background job that must not run
    /// twice (sending, triggering, deleting):
    /// <code>
    /// await using (await liveInstance.EnterJobAsync("discord-sender", stoppingToken))
    /// {
    ///     await SendPendingAsync(stoppingToken);
    /// }
    /// </code>
    /// A run the old copy started before traffic moved finishes first; the new copy's run waits for it. A copy
    /// that is not live never starts a run. The lock is a file lock, so a copy that crashes releases it.
    /// </summary>
    /// <param name="job">The job's name, the same in every copy: letters, digits, '.', '_' and '-'.</param>
    public async Task<IAsyncDisposable> EnterJobAsync(string job, CancellationToken cancellationToken)
    {
        if (!JobNamePattern().IsMatch(job))
        {
            throw new ArgumentException("Use letters, digits, '.', '_' and '-' only.", nameof(job));
        }

        while (true)
        {
            await WaitUntilLiveAsync(cancellationToken);
            if (lockDirectory is null)
            {
                return NoLock.Instance;
            }

            var lockFile = await AcquireAsync(Path.Combine(lockDirectory, $"job-{job}.lock"), cancellationToken);
            // Traffic may have moved while this copy waited for the lock.
            if (IsLive)
            {
                return new JobLock(lockFile);
            }

            await lockFile.DisposeAsync();
        }
    }

    private async Task<FileStream> AcquireAsync(string path, CancellationToken cancellationToken)
    {
        while (true)
        {
            try
            {
                // FileShare.None is an exclusive advisory lock (flock) on Linux, and a sharing lock on Windows.
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException)
            {
                await Task.Delay(pollInterval, cancellationToken);
            }
        }
    }

    /// <summary>Whether the symlink <paramref name="link"/>, whose target is <paramref name="linkTarget"/>
    /// (relative to the link's directory, or absolute), points at <paramref name="instanceSocket"/>. Linux
    /// paths, compared as text.</summary>
    public static bool PointsAt(string link, string? linkTarget, string instanceSocket)
    {
        if (string.IsNullOrEmpty(linkTarget))
        {
            return false;
        }

        var target = linkTarget.StartsWith('/')
            ? linkTarget
            : link[..(link.LastIndexOf('/') + 1)] + linkTarget;
        return string.Equals(Normalize(target), Normalize(instanceSocket), StringComparison.Ordinal);
    }

    private static string Normalize(string path)
    {
        var parts = new List<string>();
        foreach (var part in path.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == "..")
            {
                if (parts.Count > 0)
                {
                    parts.RemoveAt(parts.Count - 1);
                }
            }
            else if (part != ".")
            {
                parts.Add(part);
            }
        }

        return "/" + string.Join('/', parts);
    }

    [GeneratedRegex("^[A-Za-z0-9._-]{1,100}$")]
    private static partial Regex JobNamePattern();

    private sealed class JobLock(FileStream lockFile) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => lockFile.DisposeAsync();
    }

    private sealed class NoLock : IAsyncDisposable
    {
        public static readonly NoLock Instance = new();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

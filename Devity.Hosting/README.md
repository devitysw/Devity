# Devity.Hosting

Helpers for ASP.NET Core apps that are deployed blue/green (Fleet's VPS, `hosts/vps/dotnet-apps.nix`):
during a deploy two copies of the app run for a while, the new one checked by `/healthz` before it gets
traffic, the old one draining before it stops.

- `LiveInstance`: whether this copy is the live one, and a lock that keeps a background job from running
  in both copies at once.
- `/healthz`: 200 when the process runs and the database answers.

Outside such a deploy (no `FLEET_INSTANCE_SOCKET` / `FLEET_LIVE_SOCKET`, e.g. locally) the process is
always live and the job lock does nothing.

## Installation

```powershell
Install-Package Devity.Hosting
```

## Defaults for every app: `AddDevityDefaults`

One call for what every Devity app sets up the same way. On `Devity.Sdk` the package is referenced implicitly.

```csharp
builder.AddDevityDefaults<ApplicationDbContext>(o =>
{
    o.ApplicationName = "Nexlo.Web";          // keep the app's existing Data Protection name
    o.Cultures = ["sk", "en"];                // optional: request localization
    o.SecurityHeaders.ContentSecurityPolicy = "default-src 'self'; …"; // optional
});
// the app's own services
var app = builder.Build();
await app.MigrateDatabaseAsync<ApplicationDbContext>();
app.UseDevityDefaults();                      // first in the pipeline
// the app's own middleware and endpoints
```

`AddDevityDefaults()` without a DbContext is for apps without EF Core (no database check; Data Protection keys go
to `o.DataProtectionKeysPath`).

| Part | Default | What it does | Switch |
|---|---|---|---|
| Nexlo | on | `AddNexloExceptionReporting` from the `Nexlo:Client` section, else `Nexlo`; host `https://nexlo.devity.sk`, version from the entry assembly. Off, with a log line, when there is no ApiKey. | `o.Nexlo`, `o.ConfigureNexlo` |
| Health | on | `LiveInstance`, `OwnServer`, `/healthz` with the database check, and outside Development unhealthy while the error or not-found page is missing or needs sign-in. | `o.HealthChecks` |
| Forwarded headers | on | X-Forwarded-For/-Proto from loopback and the Unix socket; inside a container also the container's own network (Docker's gateway and rootless Podman's port relay are on it; off with `TrustContainerNetwork = false` on the host's network, e.g. `Network=pasta`); plus `Devity:ForwardedHeaders:KnownNetworks`. Logs whom it trusts, warns once about X-Forwarded-For from anyone else. | `o.ForwardedHeaders` |
| Data Protection | on | `SetApplicationName` + keys in the database (`IDataProtectionKeyContext`) or `o.DataProtectionKeysPath`. Outside Development, startup fails when keys would stay per process. | `o.DataProtection` |
| Error pages | on | Outside Development `UseExceptionHandler("/Error")`; `/not-found` re-executed for bodiless 4xx/5xx, except under `o.ApiPathPrefixes` (default `/api`). | `o.ErrorPath`, `o.NotFoundPath` |
| HSTS | on | Outside Development, independent of the error page. | `o.Hsts` |
| HTTPS redirect | on | `UseHttpsRedirection` only when the app serves https itself (an https endpoint or `https_port`); behind nginx, which ends TLS and redirects itself, nothing, and no "failed to determine the https port" warning. Never for `/healthz`. Drop the app's own `UseHttpsRedirection()` (warning DEVITY006). | `o.HttpsRedirection` |
| Cookies | on | Auth cookies HttpOnly, SameSite=Lax, Secure (SameAsRequest in Development). `o.CookiePrefix` names them `<prefix>.Auth`/`.External`/`.Antiforgery`. The antiforgery cookie keeps the framework's Secure setting. | `o.Cookies` |
| Localization | off | Set `o.Cultures` (first = default), `o.CultureCookieName`. | |
| Blazor | on | `DetailedErrors` in Development only. | `o.Blazor` |
| Security headers | on | `nosniff`, `Referrer-Policy`, `Permissions-Policy`, `X-Frame-Options: SAMEORIGIN`, each only when the response has none; `o.SecurityHeaders.ContentSecurityPolicy` replaces any CSP. | `o.SecurityHeaders` |
| Logging | on | Levels every app used to repeat: `Default` Information, `Microsoft.AspNetCore`, `Microsoft.EntityFrameworkCore.Database.Command` and `System.Net.Http.HttpClient` Warning, below every other source, so the app's own `Logging:LogLevel` wins; an app needs no `Logging` section. Under systemd (`JOURNAL_STREAM`): the systemd console format (one line, syslog priority). In a container: one line, UTC timestamps, no colours. | `o.Logging` |
| Shutdown timeout | 10 s | Fleet's drain is over by then. | `o.ShutdownTimeout` |
| Secrets check | on | Outside Development, warns about passwords, API keys and secrets that come from appsettings*.json. | `o.WarnAboutSecretsInFiles` |

Everything is registered with `Configure`/`TryAdd`, so the app's own configuration after `AddDevityDefaults` wins.

## Retrying database operations: `EnableDevityRetryOnFailure`

```csharp
options.UseMySql(connectionString, serverVersion, mysql => mysql.EnableDevityRetryOnFailure());
```

While MySQL restarts (Fleet's VPS upgrades NixOS at 03:00 and MySQL is then down for about half a minute) a query
waits and retries instead of failing: up to 6 times within 30 seconds. Unlike the provider's own
`EnableRetryOnFailure()`, it also retries a connection lost in the middle of a request (an `IOException` from the
driver), which otherwise fails the request even with retries on. DEVITY008 warns about a `UseMySql` without it.

With retries on, EF refuses a transaction the app opens itself unless it runs through the strategy, with a new
DbContext for each attempt:

```csharp
await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
{
    await using var attempt = await dbContextFactory.CreateDbContextAsync();
    await using var transaction = await attempt.Database.BeginTransactionAsync();
    // …
    await attempt.SaveChangesAsync();
    await transaction.CommitAsync();
});
```

## Recurring jobs: `DevityRecurringJob`

```csharp
public sealed class CleanupJob(IServiceProvider services) : DevityRecurringJob(services)
{
    protected override TimeSpan Interval => TimeSpan.FromHours(1);

    protected override async Task RunOnceAsync(IServiceProvider scoped, CancellationToken cancellationToken)
    {
        var db = scoped.GetRequiredService<ApplicationDbContext>();
        …
    }
}

builder.Services.AddDevityJob<CleanupJob>();
```

Each run waits until this copy is live and holds the job's lock (`EnterJobAsync`, below), gets a new DI scope, and
logs an exception at Error and goes on. Shutdown ends the wait between runs at once. `InitialDelay` (default one
interval), `RunWhenNotLive` and `Name` can be overridden.

Override `NextDelay` when the wait between runs is not always `Interval`. It is asked once after every run, with the
exception the run failed with (null after a success):

```csharp
// A day after a success, an hour after a failure.
protected override TimeSpan NextDelay(Exception? failure) => failure is null ? Interval : TimeSpan.FromHours(1);
```

A negative wait counts as zero, so "what is left until the next run is due" needs no check, but make sure the run
moves the due time on, or the job runs without a pause. If the wait depends on something the run reads (e.g. a time in
the database), let `RunOnceAsync` keep it in a field and return it here. `Timeout.InfiniteTimeSpan` means no further
run. If `NextDelay` throws, that is logged and the wait is `Interval`.

## Setup without the defaults

```csharp
using Devity.Hosting;

builder.Services.AddDevityHosting<ApplicationDbContext>(); // LiveInstance + database health check
...
app.MapDevityHealthChecks(); // GET /healthz
```

`AddDevityHosting` uses `IDbContextFactory<TContext>` when it is registered, else the scoped context.

## Background jobs

Wrap each run of a job that must not happen twice (sending e-mail or notifications, triggering builds,
deleting) in `EnterJobAsync`:

```csharp
public sealed class SenderHostedService(LiveInstance liveInstance, ...) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await using (await liveInstance.EnterJobAsync("sender", stoppingToken))
            {
                try
                {
                    await SendPendingAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
                {
                    logger.LogWarning(ex, "Sending failed.");
                }
            }

            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        }
    }
}
```

`EnterJobAsync(job)` returns once this copy is live **and** no other copy holds the job's lock, and holds
the lock until the lease is disposed:

- a copy that is not live (the new one before the switch, the old one after it) never starts a run;
- a run the old copy started before traffic moved finishes; the new copy's first run waits for it;
- the lock is a file lock next to the copy's socket, so a crashed copy releases it.

A run is never cancelled because traffic moved: an interrupted run (a message sent but not yet marked as
sent) is what would cause the duplicate. Give every job its own name, the same in both copies.

`IsLive` and `WaitUntilLiveAsync` are there for code that only needs to know, not to wait for other copies.

## Health endpoint

`MapDevityHealthChecks()` maps `/healthz` (`HostingExtensions.HealthPath`): `200 Healthy` or
`503 Unhealthy`, anonymous and without rate limiting. It checks the database only, never e-mail or other
outside services, so an outage of those does not block a deploy. It answers only callers on the same machine
and gives everyone else a 404: the Unix socket, loopback (nginx on the host, after forwarded headers), or a trusted
proxy that forwards no one (the host checking a container through its published port). Fleet's nginx also answers it on
localhost only, but its rule matches the exact path, and routing ignores case.

With `AddDevityDefaults` it also checks the app's setup (`devity-setup`): the error and not-found pages must be
endpoints a signed-out visitor can open. Outside Development a problem makes it unhealthy, so that copy never goes
live; the problem is logged at startup. See "Production checks" in Devity.Sdk's README for the build-time half.

## Calling the app's own server

Under a blue/green deploy Kestrel listens on a Unix socket, not a port, so a URL built from a port or from
the public host name does not reach this copy. `OwnServer` (registered by `AddDevityHosting`) connects to
whatever Kestrel listens on:

```csharp
using var client = ownServer.CreateClient();   // BaseAddress is this server
var status = await client.GetStringAsync("api/status");
```

`CreateHandler()` gives the handler alone, and `ConnectWebSocketAsync()` a WebSocket through it.
Once the app is stopping, all of them refuse to connect: a client with automatic reconnect (a SignalR
hub connection) would otherwise reconnect to the stopping copy as soon as shutdown closes its
connection, and Kestrel would wait for it until its 30 s shutdown timeout runs out. For a
SignalR client connecting to the app's own hub, use `WithOwnServerUrl` from
[Devity.Hosting.SignalR](../Devity.Hosting.SignalR/README.md).

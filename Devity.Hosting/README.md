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

## Setup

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
outside services, so an outage of those does not block a deploy. Keep it off the internet: Fleet's nginx
answers it on localhost only.

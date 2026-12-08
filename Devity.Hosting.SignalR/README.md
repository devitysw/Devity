# Devity.Hosting.SignalR

Connect a SignalR client to the app's **own** hub, for example a Blazor Server page that receives
hub pushes through its own `HubConnection`. It works whether Kestrel listens on a port or on a Unix
socket, as it does under a blue/green deploy (Fleet), and the connection stays in this process
instead of going out through the public host name and the reverse proxy.

## Setup

`AddDevityHosting<TContext>()` from [Devity.Hosting](../Devity.Hosting/README.md) registers
`OwnServer`. Inject it and build the connection:

```csharp
using Devity.Hosting;
using Devity.Hosting.SignalR;

public class HubService(OwnServer ownServer)
{
    public HubConnection MakeHubConnection(string hubPath) =>
        new HubConnectionBuilder()
            .WithAutomaticReconnect()
            .WithOwnServerUrl(ownServer, hubPath)
            .Build();
}
```

Build connections after the app has started (in a page or a service, not in `Program.cs`): the
server's address is known only then.

## Why it is needed

Under Fleet's blue/green deploys each copy of the app listens on
`http://unix:/run/fleet-apps/<app>/<colour>.sock`. A URL made from Kestrel's address
(`http://unix:/...`) is not one `HttpClient` can connect to, and the public host name reaches whichever
copy is live, not necessarily this one. `WithOwnServerUrl` connects over the socket instead: HTTP through
`OwnServer.CreateHandler()`, and WebSockets through `OwnServer.ConnectWebSocketAsync()`, because SignalR's
WebSockets transport ignores `HttpMessageHandlerFactory`. On a port it connects to loopback, as before.

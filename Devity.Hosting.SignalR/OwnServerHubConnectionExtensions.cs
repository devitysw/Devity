using Microsoft.AspNetCore.SignalR.Client;

namespace Devity.Hosting.SignalR;

public static class OwnServerHubConnectionExtensions
{
    /// <summary>
    /// Connects to <paramref name="hubPath"/> on this app's own server (<see cref="OwnServer"/>), whether
    /// Kestrel listens on a port or on a Unix socket (blue/green deploys), without going out through
    /// the public host name and the reverse proxy. All transports work, WebSockets included: SignalR's
    /// WebSockets do not use <c>HttpMessageHandlerFactory</c>, so this also sets a WebSocket factory.
    /// <code>
    /// new HubConnectionBuilder()
    ///     .WithAutomaticReconnect()
    ///     .WithOwnServerUrl(ownServer, "/displayhub")
    ///     .Build();
    /// </code>
    /// The server's address is read when the connection is built, so build it after the app has started.
    /// </summary>
    public static IHubConnectionBuilder WithOwnServerUrl(
        this IHubConnectionBuilder builder,
        OwnServer ownServer,
        string hubPath)
    {
        return builder.WithUrl(ownServer.Uri(hubPath), options =>
        {
            options.HttpMessageHandlerFactory = _ => ownServer.CreateHandler();
            options.WebSocketFactory = (context, cancellationToken) =>
                ownServer.ConnectWebSocketAsync(context.Uri, cancellationToken);
        });
    }
}

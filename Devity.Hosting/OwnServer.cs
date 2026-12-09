using System.Net.Sockets;
using System.Net.WebSockets;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Hosting;

namespace Devity.Hosting;

/// <summary>
/// The app's own server, for an app that calls itself (its own SignalR hub, its own API).
/// Under a blue/green deploy (Fleet) Kestrel listens on a Unix socket
/// (<c>http://unix:/run/fleet-apps/&lt;app&gt;/&lt;colour&gt;.sock</c>), not a port, so a URL built
/// from a port or from the public host name does not reach this copy. This connects to
/// whatever Kestrel listens on, socket or port, and stays in this process.
/// Registered by <see cref="HostingExtensions.AddDevityHosting{TContext}"/>.
/// <para>
/// Once the app is stopping it connects no more: on shutdown SignalR closes every hub connection, and a
/// client with automatic reconnect would at once open a new one to this same, stopping server, which
/// Kestrel then waits for until its shutdown timeout (30 s) runs out. Such calls fail instead.
/// </para>
/// </summary>
public sealed class OwnServer(IServer server, IHostApplicationLifetime? lifetime = null)
{
    private readonly CancellationToken _stopping = lifetime?.ApplicationStopping ?? CancellationToken.None;
    private OwnServerAddress? _address;

    /// <summary>
    /// The address calls go to: a Unix socket if Kestrel listens on one, else its first
    /// plain-HTTP address, else its first HTTPS one. Known once the server has started.
    /// </summary>
    /// <exception cref="InvalidOperationException">The server listens nowhere (yet).</exception>
    public OwnServerAddress Address => _address ??=
        OwnServerAddress.Choose(server.Features.Get<IServerAddressesFeature>()?.Addresses ?? [])
        ?? throw new InvalidOperationException(
            "The server has no address to call itself on: it has not started, or it listens nowhere.");

    /// <summary>The base URL for calls to this server, ending in a slash. For a Unix socket the
    /// host name is only a placeholder; use <see cref="CreateHandler"/> or <see cref="CreateClient"/>.</summary>
    public Uri BaseUri => Address.BaseUri;

    /// <summary>A URL on this server, e.g. <c>Uri("/displayhub")</c>.</summary>
    public Uri Uri(string path) => new(BaseUri, path.TrimStart('/'));

    /// <summary>An HTTP handler that connects to this server, over its socket when it has one.
    /// Its requests fail with <see cref="HttpRequestException"/> once the app is stopping.</summary>
    public HttpMessageHandler CreateHandler() => new RefuseWhileStoppingHandler(CreateSocketsHandler(), _stopping);

    private SocketsHttpHandler CreateSocketsHandler()
    {
        var socketPath = Address.SocketPath;
        if (socketPath is null)
            return new SocketsHttpHandler();

        return new SocketsHttpHandler
        {
            ConnectCallback = async (_, cancellationToken) =>
            {
                var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                try
                {
                    await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), cancellationToken);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
        };
    }

    /// <summary>An <see cref="HttpClient"/> for this server, with <see cref="BaseUri"/> as its base address.</summary>
    public HttpClient CreateClient() => new(CreateHandler()) { BaseAddress = BaseUri };

    /// <summary>
    /// A WebSocket to <paramref name="uri"/> on this server, through <see cref="CreateHandler"/>.
    /// For clients whose WebSockets do not use an HTTP handler of their own (SignalR's).
    /// Fails with <see cref="WebSocketException"/> once the app is stopping.
    /// </summary>
    public async ValueTask<WebSocket> ConnectWebSocketAsync(Uri uri, CancellationToken cancellationToken)
    {
        if (_stopping.IsCancellationRequested)
            throw new WebSocketException(StoppingMessage);

        var webSocket = new ClientWebSocket();
        try
        {
            await webSocket.ConnectAsync(uri, new HttpMessageInvoker(CreateHandler()), cancellationToken);
            return webSocket;
        }
        catch
        {
            webSocket.Dispose();
            throw;
        }
    }

    private const string StoppingMessage = "The app is stopping: it no longer connects to its own server.";

    private sealed class RefuseWhileStoppingHandler(HttpMessageHandler inner, CancellationToken stopping)
        : DelegatingHandler(inner)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (stopping.IsCancellationRequested)
                throw new HttpRequestException(StoppingMessage);

            return base.SendAsync(request, cancellationToken);
        }
    }
}

/// <summary>Where <see cref="OwnServer"/> connects: a base URL, and the Unix socket behind it if any.</summary>
public sealed record OwnServerAddress(Uri BaseUri, string? SocketPath)
{
    private const string UnixPrefix = "http://unix:";
    private static readonly Uri SocketBaseUri = new("http://localhost/");

    /// <summary>
    /// One Kestrel address as something to connect to: <c>http://unix:/path</c> as that socket,
    /// a wildcard host (<c>+</c>, <c>*</c>, <c>0.0.0.0</c>, <c>[::]</c>) as loopback. Null if it is
    /// not an address.
    /// </summary>
    public static OwnServerAddress? Parse(string? address)
    {
        if (string.IsNullOrWhiteSpace(address))
            return null;

        if (address.StartsWith(UnixPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var path = address[UnixPrefix.Length..];
            return path.Length > 0 ? new OwnServerAddress(SocketBaseUri, path) : null;
        }

        var connectable = address
            .Replace("://+:", "://127.0.0.1:")
            .Replace("://*:", "://127.0.0.1:")
            .Replace("://0.0.0.0:", "://127.0.0.1:")
            .Replace("://[::]:", "://127.0.0.1:");

        if (!System.Uri.TryCreate(connectable, UriKind.Absolute, out var uri)
            || (uri.Scheme != System.Uri.UriSchemeHttp && uri.Scheme != System.Uri.UriSchemeHttps))
            return null;

        return new OwnServerAddress(new Uri(uri.GetLeftPart(UriPartial.Authority) + "/"), null);
    }

    /// <summary>The best of the server's addresses: a Unix socket, else plain HTTP, else HTTPS.</summary>
    public static OwnServerAddress? Choose(IEnumerable<string> addresses)
    {
        var parsed = addresses.Select(Parse).OfType<OwnServerAddress>().ToList();
        return parsed.FirstOrDefault(a => a.SocketPath is not null)
            ?? parsed.FirstOrDefault(a => a.BaseUri.Scheme == System.Uri.UriSchemeHttp)
            ?? parsed.FirstOrDefault();
    }
}

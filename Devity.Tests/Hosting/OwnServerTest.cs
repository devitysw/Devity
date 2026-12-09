using Devity.Hosting;
using Devity.Hosting.SignalR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Devity.Tests.Hosting;

public class OwnServerTest
{
    [TestCase("http://unix:/run/fleet-apps/app/blue.sock", "http://localhost/", "/run/fleet-apps/app/blue.sock")]
    [TestCase("HTTP://UNIX:/tmp/a.sock", "http://localhost/", "/tmp/a.sock")]
    [TestCase("http://127.0.0.1:5650", "http://127.0.0.1:5650/", null)]
    [TestCase("http://+:5650", "http://127.0.0.1:5650/", null)]
    [TestCase("http://*:5650", "http://127.0.0.1:5650/", null)]
    [TestCase("http://0.0.0.0:5650", "http://127.0.0.1:5650/", null)]
    [TestCase("http://[::]:5650", "http://127.0.0.1:5650/", null)]
    [TestCase("http://localhost:5070", "http://localhost:5070/", null)]
    [TestCase("https://localhost:7152", "https://localhost:7152/", null)]
    public void Parse(string address, string baseUri, string? socketPath)
    {
        var parsed = OwnServerAddress.Parse(address);

        Assert.That(parsed, Is.Not.Null);
        Assert.That(parsed!.BaseUri, Is.EqualTo(new Uri(baseUri)));
        Assert.That(parsed.SocketPath, Is.EqualTo(socketPath));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("http://unix:")]
    [TestCase("not an address")]
    [TestCase("ftp://127.0.0.1:21")]
    public void Parse_NotAnAddress(string? address) => Assert.That(OwnServerAddress.Parse(address), Is.Null);

    [Test]
    public void Choose_PrefersSocketThenPlainHttp()
    {
        Assert.That(
            OwnServerAddress.Choose(["https://localhost:7152", "http://localhost:5070", "http://unix:/tmp/a.sock"])!.SocketPath,
            Is.EqualTo("/tmp/a.sock"));
        Assert.That(
            OwnServerAddress.Choose(["https://localhost:7152", "http://localhost:5070"])!.BaseUri,
            Is.EqualTo(new Uri("http://localhost:5070/")));
        Assert.That(OwnServerAddress.Choose(["https://localhost:7152"])!.BaseUri, Is.EqualTo(new Uri("https://localhost:7152/")));
        Assert.That(OwnServerAddress.Choose([]), Is.Null);
    }

    [Test]
    public void Address_WithoutAddresses_Throws()
    {
        var ownServer = new OwnServer(new FakeServer());

        Assert.That(() => ownServer.BaseUri, Throws.InvalidOperationException);
    }

    [Test]
    public void Uri_JoinsThePath()
    {
        var ownServer = new OwnServer(new FakeServer("http://127.0.0.1:5650"));

        Assert.That(ownServer.Uri("/displayhub"), Is.EqualTo(new Uri("http://127.0.0.1:5650/displayhub")));
        Assert.That(ownServer.Uri("api/x"), Is.EqualTo(new Uri("http://127.0.0.1:5650/api/x")));
    }

    [Test]
    public async Task CreateClient_OverUnixSocket()
    {
        await using var app = await StartAsync(UnixSocket());

        using var client = app.Services.GetRequiredService<OwnServer>().CreateClient();

        Assert.That(await client.GetStringAsync("ping"), Is.EqualTo("pong"));
    }

    [Test]
    public async Task HubConnection_OverUnixSocket_UsesWebSockets()
    {
        await using var app = await StartAsync(UnixSocket());

        Assert.That(await HubTransportAsync(app), Is.EqualTo("WebSockets"));
    }

    [Test]
    public async Task HubConnection_OverTcp_UsesWebSockets()
    {
        await using var app = await StartAsync(null);

        Assert.That(await HubTransportAsync(app), Is.EqualTo("WebSockets"));
    }

    // SignalR closes hub connections on shutdown; one with automatic reconnect must not open a new one
    // to the stopping server, or Kestrel waits for it until its shutdown timeout (30 s) runs out.
    [TestCase(true)]
    [TestCase(false)]
    public async Task HubConnection_WithAutomaticReconnect_DoesNotHoldUpShutdown(bool overUnixSocket)
    {
        var app = await StartAsync(overUnixSocket ? UnixSocket() : null);
        await using var connection = new HubConnectionBuilder()
            .WithAutomaticReconnect()
            .WithOwnServerUrl(app.Services.GetRequiredService<OwnServer>(), "/testhub")
            .Build();
        await connection.StartAsync();

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        await app.StopAsync();
        stopwatch.Stop();
        await app.DisposeAsync();

        Assert.That(stopwatch.Elapsed, Is.LessThan(TimeSpan.FromSeconds(5)));
    }

    [Test]
    public async Task Calls_WhileStopping_Fail()
    {
        await using var app = await StartAsync(UnixSocket());
        var ownServer = app.Services.GetRequiredService<OwnServer>();
        using var client = ownServer.CreateClient();

        app.Services.GetRequiredService<IHostApplicationLifetime>().StopApplication();

        Assert.That(() => client.GetStringAsync("ping"), Throws.InstanceOf<HttpRequestException>());
        Assert.That(
            async () => await ownServer.ConnectWebSocketAsync(ownServer.Uri("/testhub"), CancellationToken.None),
            Throws.InstanceOf<System.Net.WebSockets.WebSocketException>());
    }

    private static string UnixSocket() =>
        Path.Combine(Path.GetTempPath(), $"devity-own-{Guid.NewGuid():N}.sock");

    // A server on a Unix socket, or on a free loopback port when socketPath is null.
    private static async Task<WebApplication> StartAsync(string? socketPath)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            if (socketPath is null)
                kestrel.Listen(System.Net.IPAddress.Loopback, 0);
            else
                kestrel.ListenUnixSocket(socketPath);
        });
        builder.Services.AddSignalR();
        builder.Services.AddSingleton<OwnServer>();

        var app = builder.Build();
        app.MapGet("/ping", () => "pong");
        app.MapHub<TransportHub>("/testhub");
        await app.StartAsync();
        return app;
    }

    private static async Task<string> HubTransportAsync(WebApplication app)
    {
        await using var connection = new HubConnectionBuilder()
            .WithOwnServerUrl(app.Services.GetRequiredService<OwnServer>(), "/testhub")
            .Build();
        await connection.StartAsync();
        return await connection.InvokeAsync<string>(nameof(TransportHub.Transport));
    }

    private class TransportHub : Hub
    {
        public string Transport() =>
            Context.Features.Get<IHttpTransportFeature>()?.TransportType.ToString() ?? "unknown";
    }

    private sealed class FakeServer : IServer
    {
        public FakeServer(params string[] addresses)
        {
            var feature = new ServerAddressesFeature();
            foreach (var address in addresses)
                feature.Addresses.Add(address);
            Features.Set<IServerAddressesFeature>(feature);
        }

        public IFeatureCollection Features { get; } = new FeatureCollection();

        public Task StartAsync<TContext>(IHttpApplication<TContext> application, CancellationToken cancellationToken)
            where TContext : notnull => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public void Dispose() { }
    }
}

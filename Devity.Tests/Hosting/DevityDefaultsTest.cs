using System.Net;
using Microsoft.AspNetCore.Antiforgery;
using Devity.Hosting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Devity.Tests.Hosting;

public class DevityDefaultsTest
{
    private sealed class KeysContext(DbContextOptions<KeysContext> options) : DbContext(options), IDataProtectionKeyContext
    {
        public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    }

    private sealed class PlainContext(DbContextOptions<PlainContext> options) : DbContext(options);

    private sealed class ListLoggerProvider : ILoggerProvider, ILogger
    {
        private readonly List<string> messages = [];

        public string[] Messages
        {
            get
            {
                lock (messages)
                {
                    return [.. messages];
                }
            }
        }

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (messages)
            {
                messages.Add(formatter(state, exception));
            }
        }

        public void Dispose()
        {
        }
    }

    private static WebApplicationBuilder NewBuilder(string environment, Dictionary<string, string?>? settings = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(settings ?? []);
        return builder;
    }

    private static async Task<WebApplication> StartAsync(
        WebApplicationBuilder builder,
        Action<WebApplication>? map = null)
    {
        var app = builder.Build();
        app.UseDevityDefaults();
        map?.Invoke(app);
        await app.StartAsync();
        return app;
    }

    [Test]
    public void Logging_QuietsFrameworkNoise_UnlessTheAppSaysOtherwise()
    {
        var quiet = NewBuilder(Environments.Production);
        quiet.AddDevityDefaults(o => o.DataProtection = false);
        using var quietApp = quiet.Build();
        var quietLogs = quietApp.Services.GetRequiredService<ILoggerFactory>();

        var chatty = NewBuilder(Environments.Production, new() { ["Logging:LogLevel:Microsoft.AspNetCore"] = "Debug" });
        chatty.AddDevityDefaults(o => o.DataProtection = false);
        using var chattyApp = chatty.Build();

        Assert.Multiple(() =>
        {
            Assert.That(quietLogs.CreateLogger("Microsoft.AspNetCore.Routing").IsEnabled(LogLevel.Information), Is.False);
            Assert.That(quietLogs.CreateLogger("Microsoft.AspNetCore.Routing").IsEnabled(LogLevel.Warning), Is.True);
            Assert.That(quietLogs.CreateLogger("Microsoft.EntityFrameworkCore.Database.Command").IsEnabled(LogLevel.Information), Is.False);
            Assert.That(quietLogs.CreateLogger("System.Net.Http.HttpClient.Nexlo.NuGet.ClientHandler").IsEnabled(LogLevel.Information), Is.False);
            Assert.That(quietLogs.CreateLogger("MyApp.Jobs").IsEnabled(LogLevel.Information), Is.True);
            Assert.That(quietLogs.CreateLogger("MyApp.Jobs").IsEnabled(LogLevel.Debug), Is.False);
            Assert.That(chattyApp.Services.GetRequiredService<ILoggerFactory>()
                .CreateLogger("Microsoft.AspNetCore.Routing").IsEnabled(LogLevel.Debug), Is.True);
        });
    }

    [Test]
    public async Task Healthz_AnswersWithTheDatabaseCheck()
    {
        var builder = NewBuilder(Environments.Development);
        builder.Services.AddDbContext<KeysContext>(o => o.UseInMemoryDatabase(nameof(Healthz_AnswersWithTheDatabaseCheck)));
        builder.AddDevityDefaults<KeysContext>();
        await using var app = await StartAsync(builder);

        var response = await app.GetTestClient().GetAsync("/healthz");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("Healthy"));
    }

    [Test]
    public async Task SecurityHeaders_AreAdded_UnlessTheAppSetItsOwn()
    {
        var builder = NewBuilder(Environments.Development);
        builder.AddDevityDefaults(o => o.SecurityHeaders.ContentSecurityPolicy = "default-src 'self'");
        await using var app = await StartAsync(builder, app =>
        {
            app.MapGet("/", () => "hi");
            app.MapGet("/framed", (HttpContext context) =>
            {
                context.Response.Headers["X-Frame-Options"] = "ALLOW-FROM https://example.com";
                return "framed";
            });
        });
        var client = app.GetTestClient();

        var response = await client.GetAsync("/");
        Assert.That(response.Headers.GetValues("X-Content-Type-Options"), Is.EqualTo(new[] { "nosniff" }));
        Assert.That(response.Headers.GetValues("Referrer-Policy"), Is.EqualTo(new[] { "strict-origin-when-cross-origin" }));
        Assert.That(response.Headers.GetValues("X-Frame-Options"), Is.EqualTo(new[] { "SAMEORIGIN" }));
        Assert.That(response.Headers.GetValues("Content-Security-Policy"), Is.EqualTo(new[] { "default-src 'self'" }));
        Assert.That(response.Headers.Contains("Permissions-Policy"), Is.True);

        var framed = await client.GetAsync("/framed");
        Assert.That(framed.Headers.GetValues("X-Frame-Options"), Is.EqualTo(new[] { "ALLOW-FROM https://example.com" }));
    }

    [Test]
    public async Task ContentSecurityPolicy_ReplacesTheFrameworksOwn()
    {
        var builder = NewBuilder(Environments.Development);
        builder.AddDevityDefaults(o => o.SecurityHeaders.ContentSecurityPolicy = "default-src 'self'; frame-ancestors 'self'");
        await using var app = await StartAsync(builder, app => app.MapGet("/", (HttpContext context) =>
        {
            context.Response.Headers.ContentSecurityPolicy = "frame-ancestors 'self'";
            return "hi";
        }));

        var response = await app.GetTestClient().GetAsync("/");

        Assert.That(response.Headers.GetValues("Content-Security-Policy"),
            Is.EqualTo(new[] { "default-src 'self'; frame-ancestors 'self'" }));
    }

    [Test]
    public async Task FrameOptions_CanBeSwitchedOff()
    {
        var builder = NewBuilder(Environments.Development);
        builder.AddDevityDefaults(o => o.SecurityHeaders.FrameOptions = null);
        await using var app = await StartAsync(builder, app => app.MapGet("/", () => "hi"));

        var response = await app.GetTestClient().GetAsync("/");

        Assert.That(response.Headers.Contains("X-Frame-Options"), Is.False);
    }

    [TestCase(null, null, TestName = "FrameOptions: off, also on a page with a form")]
    [TestCase("DENY", "DENY", TestName = "FrameOptions: DENY, not antiforgery's SAMEORIGIN, on a page with a form")]
    public async Task FrameOptions_AreDevitysAlone_OnPagesWithAForm(string? frameOptions, string? expected)
    {
        var builder = NewBuilder(Environments.Development);
        builder.Services.AddAntiforgery();
        builder.AddDevityDefaults(o => o.SecurityHeaders.FrameOptions = frameOptions);
        await using var app = await StartAsync(builder, app => app.MapGet("/form", (HttpContext context, IAntiforgery antiforgery) =>
        {
            // What a page with a form does: antiforgery adds X-Frame-Options: SAMEORIGIN unless told not to.
            antiforgery.GetAndStoreTokens(context);
            return "form";
        }));

        var response = await app.GetTestClient().GetAsync("/form");

        Assert.That(response.Headers.TryGetValues("X-Frame-Options", out var values) ? values : [],
            Is.EqualTo(expected is null ? Array.Empty<string>() : new[] { expected }));
    }

    [Test]
    public async Task StatusCodePages_SkipApiPaths()
    {
        var builder = NewBuilder(Environments.Development);
        builder.AddDevityDefaults(o => o.ApiPathPrefixes = ["/api", "/hooks"]);
        await using var app = await StartAsync(builder, app =>
        {
            app.MapGet("/not-found", () => Results.Content("the app's not-found page", "text/html"));
            app.MapGet("/missing", () => Results.StatusCode(404));
            app.MapGet("/api/missing", () => Results.StatusCode(404));
            app.MapGet("/hooks/missing", () => Results.StatusCode(404));
        });
        var client = app.GetTestClient();

        var page = await client.GetAsync("/missing");
        Assert.That(page.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(await page.Content.ReadAsStringAsync(), Is.EqualTo("the app's not-found page"));

        var api = await client.GetAsync("/api/missing");
        Assert.That(api.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(await api.Content.ReadAsStringAsync(), Is.Empty);

        var hook = await client.GetAsync("/hooks/missing");
        Assert.That(await hook.Content.ReadAsStringAsync(), Is.Empty);
    }

    [Test]
    public async Task ExceptionHandler_ReExecutesTheErrorPage_OutsideDevelopment()
    {
        var builder = NewBuilder(Environments.Production);
        builder.AddDevityDefaults(o => o.DataProtection = false);
        await using var app = await StartAsync(builder, app =>
        {
            app.Map("/Error", () => Results.Content("the app's error page", "text/html"));
            app.MapGet("/boom", string () => throw new InvalidOperationException("boom"));
        });

        var response = await app.GetTestClient().GetAsync("/boom");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.InternalServerError));
        Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("the app's error page"));
    }

    [Test]
    public async Task HttpsRedirection_WithoutAnHttpsPort_LeavesPlainHttpAlone_AndLogsNothing()
    {
        // Behind nginx: the container listens on http only, nginx ends TLS and redirects plain http itself.
        var builder = NewBuilder(Environments.Production);
        var logs = new ListLoggerProvider();
        builder.Logging.AddProvider(logs);
        builder.AddDevityDefaults(o => (o.ErrorPath, o.NotFoundPath, o.HealthChecks, o.DataProtection) = (null, null, false, false));
        await using var app = await StartAsync(builder, app => app.MapGet("/", () => "hi"));

        var response = await app.GetTestClient().GetAsync("/");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(logs.Messages, Has.None.Contains("https port"));
    }

    [TestCase("https_port")]
    [TestCase("HTTPS_PORT")]
    public async Task HttpsRedirection_WithAnHttpsPort_RedirectsPlainHttp_ButNotHealthz(string key)
    {
        var builder = NewBuilder(Environments.Production, new() { [key] = "8443" });
        builder.AddDevityDefaults(o => (o.ErrorPath, o.NotFoundPath, o.DataProtection) = (null, null, false));
        await using var app = await StartAsync(builder, app => app.MapGet("/", () => "hi"));

        var page = await app.GetTestServer().SendAsync(c =>
        {
            c.Request.Scheme = "http";
            c.Request.Host = new HostString("example.test");
            c.Request.Path = "/";
        });
        var health = await app.GetTestServer().SendAsync(c =>
        {
            c.Request.Scheme = "http";
            c.Request.Path = "/healthz";
            c.Connection.RemoteIpAddress = IPAddress.Loopback;
        });
        var secure = await app.GetTestServer().SendAsync(c =>
        {
            c.Request.Scheme = "https";
            c.Request.Path = "/";
        });

        Assert.That(page.Response.StatusCode, Is.EqualTo(StatusCodes.Status307TemporaryRedirect));
        Assert.That(page.Response.Headers.Location.ToString(), Is.EqualTo("https://example.test:8443/"));
        Assert.That(health.Response.StatusCode, Is.EqualTo(StatusCodes.Status200OK));
        Assert.That(secure.Response.StatusCode, Is.EqualTo(StatusCodes.Status200OK));
    }

    [Test]
    public async Task HttpsRedirection_Off_RedirectsNothing()
    {
        var builder = NewBuilder(Environments.Production, new() { ["https_port"] = "8443" });
        builder.AddDevityDefaults(o => (o.ErrorPath, o.NotFoundPath, o.HttpsRedirection, o.DataProtection) = (null, null, false, false));
        await using var app = await StartAsync(builder, app => app.MapGet("/", () => "hi"));

        var response = await app.GetTestClient().GetAsync("http://example.test/");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task ForwardedHeaders_FromLoopback_AreApplied()
    {
        var builder = NewBuilder(Environments.Development);
        builder.AddDevityDefaults();
        await using var app = await StartAsync(builder, app => app.MapGet("/whoami",
            (HttpContext context) => $"{context.Request.Scheme} {context.Connection.RemoteIpAddress}"));

        var context = await app.GetTestServer().SendAsync(c =>
        {
            c.Request.Path = "/whoami";
            c.Connection.RemoteIpAddress = IPAddress.Loopback;
            c.Request.Headers["X-Forwarded-For"] = "203.0.113.7";
            c.Request.Headers["X-Forwarded-Proto"] = "https";
        });

        Assert.That(context.Request.Scheme, Is.EqualTo("https"));
        Assert.That(context.Connection.RemoteIpAddress, Is.EqualTo(IPAddress.Parse("203.0.113.7")));
    }

    [Test]
    public async Task ForwardedHeaders_FromAnUnknownAddress_AreIgnored()
    {
        var builder = NewBuilder(Environments.Development);
        builder.AddDevityDefaults();
        await using var app = await StartAsync(builder, app => app.MapGet("/", () => "hi"));

        var context = await app.GetTestServer().SendAsync(c =>
        {
            c.Request.Path = "/";
            c.Connection.RemoteIpAddress = IPAddress.Parse("198.51.100.1");
            c.Request.Headers["X-Forwarded-For"] = "203.0.113.7";
            c.Request.Headers["X-Forwarded-Proto"] = "https";
        });

        Assert.That(context.Request.Scheme, Is.EqualTo("http"));
        Assert.That(context.Connection.RemoteIpAddress, Is.EqualTo(IPAddress.Parse("198.51.100.1")));
    }

    [Test]
    public async Task ForwardedHeaders_KnownNetworksComeFromConfiguration()
    {
        var builder = NewBuilder(Environments.Development, new()
        {
            [DevityForwardedHeaders.KnownNetworksKey] = "10.89.0.0/24, 10.90.0.0/24",
        });
        builder.AddDevityDefaults();
        await using var app = await StartAsync(builder, app => app.MapGet("/", () => "hi"));

        var options = app.Services.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;

        Assert.That(options.KnownIPNetworks.Select(n => n.ToString()),
            Is.SupersetOf(new[] { "10.89.0.0/24", "10.90.0.0/24" }));
    }

    [Test]
    public void ParseDefaultGateway_ReadsTheLittleEndianHexOfTheDefaultRoute()
    {
        const string route = """
            Iface	Destination	Gateway 	Flags	RefCnt	Use	Metric	Mask		MTU	Window	IRTT
            eth0	0000590A	00000000	0001	0	0	0	00FFFFFF	0	0	0
            eth0	00000000	0100590A	0003	0	0	0	00000000	0	0	0
            """;

        Assert.That(DevityForwardedHeaders.ParseDefaultGateway(route), Is.EqualTo(IPAddress.Parse("10.89.0.1")));
        Assert.That(DevityForwardedHeaders.ParseDefaultGateway("Iface\tDestination\tGateway\n"), Is.Null);
    }

    [Test]
    public void ParseContainerNetworks_RootlessPodmanBridge_IsTheBridgeNetwork()
    {
        // Crawly's container on trixx: nginx's requests arrive from 10.89.0.3 (rootlessport), not the gateway.
        const string route = """
            Iface	Destination	Gateway 	Flags	RefCnt	Use	Metric	Mask		MTU	Window	IRTT
            eth0	00000000	0100590A	0003	0	0	0	00000000	0	0	0
            eth0	0000590A	00000000	0001	0	0	0	00FFFFFF	0	0	0
            """;

        var networks = DevityForwardedHeaders.ParseContainerNetworks(route);

        Assert.That(networks.Select(n => n.ToString()), Is.EqualTo(new[] { "10.89.0.0/24" }));
        Assert.That(networks[0].Contains(IPAddress.Parse("10.89.0.3")), Is.True);
        Assert.That(networks[0].Contains(IPAddress.Parse("10.89.0.1")), Is.True);
    }

    [Test]
    public void ParseContainerNetworks_DockerBridge_IsTheBridgeNetwork()
    {
        const string route = """
            Iface	Destination	Gateway 	Flags	RefCnt	Use	Metric	Mask		MTU	Window	IRTT
            eth0	00000000	010011AC	0003	0	0	0	00000000	0	0	0
            eth0	000011AC	00000000	0001	0	0	0	0000FFFF	0	0	0
            """;

        Assert.That(DevityForwardedHeaders.ParseContainerNetworks(route).Select(n => n.ToString()),
            Is.EqualTo(new[] { "172.17.0.0/16" }));
    }

    [Test]
    public void ParseContainerNetworks_OnlyTheDefaultRoutesInterface_AndNoDefaultRouteMeansNone()
    {
        // A second network (eth1) is another app's; a /1 route is not a container network.
        const string route = """
            Iface	Destination	Gateway 	Flags	RefCnt	Use	Metric	Mask		MTU	Window	IRTT
            eth0	00000000	0100590A	0003	0	0	0	00000000	0	0	0
            eth0	0000590A	00000000	0001	0	0	0	00FFFFFF	0	0	0
            eth0	00000080	00000000	0001	0	0	0	00000080	0	0	0
            eth1	00005A0A	00000000	0001	0	0	0	00FFFFFF	0	0	0
            """;

        Assert.That(DevityForwardedHeaders.ParseContainerNetworks(route).Select(n => n.ToString()),
            Is.EqualTo(new[] { "10.89.0.0/24" }));
        Assert.That(DevityForwardedHeaders.ParseContainerNetworks(
            "Iface\tDestination\tGateway\tFlags\tRefCnt\tUse\tMetric\tMask\n"
            + "eth0\t0000590A\t00000000\t0001\t0\t0\t0\t00FFFFFF\n"), Is.Empty);
    }

    [Test]
    public void DataProtection_WithoutSharedKeys_FailsOutsideDevelopment()
    {
        var builder = NewBuilder(Environments.Production);

        var exception = Assert.Throws<InvalidOperationException>(() => builder.AddDevityDefaults<PlainContext>());

        Assert.That(exception!.Message, Does.Contain("IDataProtectionKeyContext"));
    }

    [Test]
    public async Task DataProtection_KeepsTheApplicationName_AndTheKeysInTheDatabase()
    {
        var builder = NewBuilder(Environments.Production);
        builder.Services.AddDbContext<KeysContext>(o => o.UseInMemoryDatabase(nameof(DataProtection_KeepsTheApplicationName_AndTheKeysInTheDatabase)));
        builder.AddDevityDefaults<KeysContext>(o => o.ApplicationName = "Nexlo.Web");
        await using var app = await StartAsync(builder);

        var options = app.Services.GetRequiredService<IOptions<DataProtectionOptions>>().Value;
        Assert.That(options.ApplicationDiscriminator, Is.EqualTo("Nexlo.Web"));

        app.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("test").Protect("x");
        await using var scope = app.Services.CreateAsyncScope();
        Assert.That(await scope.ServiceProvider.GetRequiredService<KeysContext>().DataProtectionKeys.CountAsync(), Is.EqualTo(1));
    }

    [Test]
    public async Task Cookies_ArePrefixed_WhenAPrefixIsSet()
    {
        var builder = NewBuilder(Environments.Production);
        builder.AddDevityDefaults(o => { o.DataProtection = false; o.CookiePrefix = "Finvio"; });
        builder.Services.AddAuthentication().AddCookie();
        await using var app = await StartAsync(builder);

        var cookie = app.Services.GetRequiredService<IOptionsMonitor<Microsoft.AspNetCore.Authentication.Cookies.CookieAuthenticationOptions>>()
            .Get("Cookies").Cookie;

        Assert.That(cookie.Name, Is.EqualTo("Finvio.Auth"));
        Assert.That(cookie.HttpOnly, Is.True);
        Assert.That(cookie.SameSite, Is.EqualTo(SameSiteMode.Lax));
        Assert.That(cookie.SecurePolicy, Is.EqualTo(CookieSecurePolicy.Always));
    }

    [Test]
    public async Task Antiforgery_WorksOverPlainHttp_OutsideDevelopment()
    {
        // Health monitors call the app's port directly over http; a page with a form must not fail there.
        var builder = NewBuilder(Environments.Production);
        builder.AddDevityDefaults(o => o.DataProtection = false);
        builder.Services.AddAntiforgery();
        await using var app = await StartAsync(builder, app => app.MapGet("/form", (HttpContext context,
            Microsoft.AspNetCore.Antiforgery.IAntiforgery antiforgery) => antiforgery.GetAndStoreTokens(context).RequestToken));

        var response = await app.GetTestClient().GetAsync("http://localhost/form");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task Localization_UsesTheFirstCultureAndTheCookie()
    {
        var builder = NewBuilder(Environments.Development);
        builder.AddDevityDefaults(o => { o.Cultures = ["sk", "en"]; o.CultureCookieName = "nx-culture"; });
        await using var app = await StartAsync(builder, app => app.MapGet("/culture",
            () => System.Globalization.CultureInfo.CurrentCulture.Name));
        var client = app.GetTestClient();

        Assert.That(await client.GetStringAsync("/culture"), Is.EqualTo("sk"));

        var request = new HttpRequestMessage(HttpMethod.Get, "/culture");
        request.Headers.Add("Cookie", "nx-culture=c=en|uic=en");
        Assert.That(await (await client.SendAsync(request)).Content.ReadAsStringAsync(), Is.EqualTo("en"));
    }

    [Test]
    public async Task ShutdownTimeout_DefaultsToTenSeconds()
    {
        var builder = NewBuilder(Environments.Development);
        builder.AddDevityDefaults();
        await using var app = await StartAsync(builder);

        Assert.That(app.Services.GetRequiredService<IOptions<HostOptions>>().Value.ShutdownTimeout,
            Is.EqualTo(TimeSpan.FromSeconds(10)));
    }

    [Test]
    public void Nexlo_WithoutAnApiKey_IsNotRegistered()
    {
        var builder = NewBuilder(Environments.Development);
        builder.AddDevityDefaults();

        Assert.That(builder.Services.Any(s => s.ServiceType.FullName == "Nexlo.Client.INexloDispatchQueue"), Is.False);
    }

    [Test]
    public void Nexlo_BindsTheClientSection_AndDefaultsTheHost()
    {
        var builder = NewBuilder(Environments.Development, new()
        {
            ["Nexlo:Client:ApiKey"] = "key-from-client-section",
            ["Nexlo:Client:Tags:area"] = "web",
        });
        builder.AddDevityDefaults();
        using var provider = builder.Services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<Nexlo.Client.NexloExceptionReportingOptions>>().Value;

        Assert.That(options.ApiKey, Is.EqualTo("key-from-client-section"));
        Assert.That(options.HostUrl, Is.EqualTo(DevityDefaultsExtensions.DefaultNexloHostUrl));
        Assert.That(options.Tags["area"], Is.EqualTo("web"));
    }

    [Test]
    public void UseDevityDefaults_WithoutAdd_SaysWhatToDo()
    {
        var builder = NewBuilder(Environments.Development);
        var app = builder.Build();

        var exception = Assert.Throws<InvalidOperationException>(() => app.UseDevityDefaults());

        Assert.That(exception!.Message, Does.Contain("AddDevityDefaults"));
    }

    [TestCase(null, null, "/healthz", 200, TestName = "Healthz: the Unix socket")]
    [TestCase("127.0.0.1", null, "/healthz", 200, TestName = "Healthz: loopback")]
    [TestCase("127.0.0.1", "127.0.0.1", "/healthz", 200, TestName = "Healthz: nginx on this host, asked from localhost")]
    [TestCase("127.0.0.1", "203.0.113.7", "/HEALTHZ", 404, TestName = "Healthz: nginx forwarding someone from outside")]
    [TestCase("10.89.0.1", null, "/healthz", 200, TestName = "Healthz: the host through a trusted container gateway")]
    [TestCase("10.89.0.1", "203.0.113.7", "/healthz", 404, TestName = "Healthz: a client forwarded by the container gateway")]
    [TestCase("198.51.100.4", null, "/healthz", 404, TestName = "Healthz: someone else, directly")]
    [TestCase("198.51.100.4", "127.0.0.1", "/healthz", 404, TestName = "Healthz: someone else, claiming to be localhost")]
    public async Task Healthz_AnswersOnlyThisMachine(string? remote, string? forwardedFor, string path, int expected)
    {
        var builder = NewBuilder(Environments.Development, new()
        {
            [DevityForwardedHeaders.KnownNetworksKey] = "10.89.0.0/24",
        });
        builder.AddDevityDefaults();
        await using var app = await StartAsync(builder);

        var context = await app.GetTestServer().SendAsync(c =>
        {
            c.Request.Path = path;
            c.Connection.RemoteIpAddress = remote is null ? null : IPAddress.Parse(remote);
            if (forwardedFor is not null)
            {
                c.Request.Headers["X-Forwarded-For"] = forwardedFor;
            }
        });

        Assert.That(context.Response.StatusCode, Is.EqualTo(expected));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Hsts_HasItsOwnSwitch_IndependentOfTheErrorPage(bool hsts)
    {
        var builder = NewBuilder(Environments.Production);
        builder.AddDevityDefaults(o =>
        {
            o.DataProtection = false;
            o.ErrorPath = null;
            o.Hsts = hsts;
        });
        await using var app = await StartAsync(builder, app => app.MapGet("/", () => "hi"));

        // HSTS is never sent for localhost, so ask as the public host over https.
        var context = await app.GetTestServer().SendAsync(c =>
        {
            c.Request.Scheme = "https";
            c.Request.Host = new HostString("app.example.com");
            c.Request.Path = "/";
        });

        Assert.That(context.Response.Headers.ContainsKey("Strict-Transport-Security"), Is.EqualTo(hsts));
    }
}

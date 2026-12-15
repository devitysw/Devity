using System.Net;
using Nexlo.Client;

namespace Devity.Hosting;

/// <summary>
/// What <see cref="DevityDefaultsExtensions.AddDevityDefaults(Microsoft.AspNetCore.Builder.WebApplicationBuilder, Action{DevityDefaultsOptions}?)"/>
/// and <see cref="DevityDefaultsExtensions.UseDevityDefaults"/> turn on. Every part can be switched off here; every
/// registration uses <c>Configure</c>/<c>TryAdd</c>, so an app's own configuration after <c>AddDevityDefaults</c> wins.
/// </summary>
public sealed class DevityDefaultsOptions
{
    /// <summary>
    /// The Data Protection application name. <b>Keep each app's existing name</b> ("Nexlo.Web",
    /// "compex-application", …): a new name makes every cookie and antiforgery token unreadable, so everyone is
    /// signed out. Default: the entry assembly's name.
    /// </summary>
    public string? ApplicationName { get; set; }

    /// <summary>Report errors to Nexlo (<c>AddNexloExceptionReporting</c>), configured from the <c>Nexlo</c>
    /// section, or <c>Nexlo:Client</c> when that one has an ApiKey. Skipped, with one log line, when no ApiKey is
    /// configured (local runs).</summary>
    public bool Nexlo { get; set; } = true;

    /// <summary>Runs after the configuration is bound, e.g. to set <see cref="NexloExceptionReportingOptions.Version"/>
    /// or tags. Default version: the entry assembly's informational version, without the "+commit" part.</summary>
    public Action<NexloExceptionReportingOptions>? ConfigureNexlo { get; set; }

    /// <summary><see cref="LiveInstance"/>, <see cref="OwnServer"/> and <c>/healthz</c> (with the database check
    /// when there is a DbContext), mapped by <c>UseDevityDefaults</c>.</summary>
    public bool HealthChecks { get; set; } = true;

    /// <summary>Which proxies' X-Forwarded-For and X-Forwarded-Proto headers to trust.</summary>
    public DevityForwardedHeadersOptions ForwardedHeaders { get; } = new();

    /// <summary>One key ring for both blue/green copies: keys in the app's database (the DbContext must implement
    /// <c>IDataProtectionKeyContext</c>) or in <see cref="DataProtectionKeysPath"/>. Outside Development, startup
    /// fails when neither is available, since keys kept per process sign everyone out on each deploy.</summary>
    public bool DataProtection { get; set; } = true;

    /// <summary>Where to keep Data Protection keys when the app has no DbContext with keys (a directory both
    /// copies share).</summary>
    public string? DataProtectionKeysPath { get; set; }

    /// <summary>The error page re-executed for an unhandled exception outside Development. <c>null</c>: no exception
    /// handler (the app handles exceptions itself).</summary>
    public string? ErrorPath { get; set; } = "/Error";

    /// <summary>HSTS outside Development, so browsers stay on https. On its own switch, so an app with its own
    /// exception handling (<see cref="ErrorPath"/> = <c>null</c>) keeps it.</summary>
    public bool Hsts { get; set; } = true;

    /// <summary>
    /// Redirects plain http to https, but only when the app itself can serve https: Kestrel has an https endpoint, or
    /// an https port is configured (<c>https_port</c>, <c>HTTPS_PORT</c>, <c>HttpsRedirectionOptions.HttpsPort</c>).
    /// Behind a proxy that ends TLS (nginx), requests arrive as https through the forwarded headers and the proxy
    /// redirects plain http itself, so nothing is redirected, and the framework's "Failed to determine the https port
    /// for redirect" warning is not logged. /healthz is never redirected, so a local check over http still gets an
    /// answer. Replaces the app's own <c>UseHttpsRedirection()</c>.
    /// </summary>
    public bool HttpsRedirection { get; set; } = true;

    /// <summary>The page re-executed for 4xx/5xx responses without a body. <c>null</c>: no status code pages.</summary>
    public string? NotFoundPath { get; set; } = "/not-found";

    /// <summary>Paths that keep bare status codes (APIs, webhooks): no status code page there.</summary>
    public IList<string> ApiPathPrefixes { get; set; } = ["/api"];

    /// <summary>HttpOnly, SameSite=Lax and Secure (SameAsRequest in Development) on the auth cookies. The antiforgery
    /// cookie keeps the framework's settings: forcing Secure on it makes every plain-http page request fail.</summary>
    public bool Cookies { get; set; } = true;

    /// <summary>When set, the cookies are named <c>&lt;prefix&gt;.Auth</c>, <c>.External</c> and <c>.Antiforgery</c>.
    /// Leave it null to keep the current names (renaming the auth cookie signs everyone out).</summary>
    public string? CookiePrefix { get; set; }

    /// <summary>Request localization: off until set. The first culture is the default. Turning it on changes number
    /// and date formatting, which is why it is not on by default.</summary>
    public IList<string>? Cultures { get; set; }

    /// <summary>The culture cookie's name; default <c>.AspNetCore.Culture</c>.</summary>
    public string? CultureCookieName { get; set; }

    /// <summary>Blazor server side: detailed errors in Development only, and an error boundary logger that drops
    /// exceptions caused by a closed circuit. Applies only when Razor components are registered.</summary>
    public bool Blazor { get; set; } = true;

    /// <summary>Baseline security headers.</summary>
    public DevitySecurityHeadersOptions SecurityHeaders { get; } = new();

    /// <summary>Default log levels (framework noise at Warning; the app's own <c>Logging:LogLevel</c> wins), and console
    /// logging that fits journald (under systemd) and containers.</summary>
    public bool Logging { get; set; } = true;

    /// <summary>How long the host waits for hosted services to stop. Fleet's drain is over by then, so a copy that
    /// still hangs is stopped rather than waiting the framework's 30 seconds. <c>null</c>: the framework's.</summary>
    public TimeSpan? ShutdownTimeout { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Outside Development, warn at startup about secrets (connection strings, *Password, *ApiKey,
    /// *Secret) that come from appsettings*.json instead of the environment or user secrets.</summary>
    public bool WarnAboutSecretsInFiles { get; set; } = true;
}

public sealed class DevityForwardedHeadersOptions
{
    /// <summary>Read X-Forwarded-For and X-Forwarded-Proto at all.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Trust any address. Only behind something that cannot be bypassed.</summary>
    public bool TrustAllProxies { get; set; }

    /// <summary>Inside a container, trust the container's own network (read from <c>/proc/net/route</c>): the host's
    /// nginx reaches a published port from it, through the gateway under Docker, through the rootless network
    /// namespace's own address on the bridge under rootless Podman. Nothing outside the host is on it. Switch it off
    /// for a container on the host's network (Podman's <c>Network=pasta</c> or host networking), where it would be
    /// the host's LAN.</summary>
    public bool TrustContainerNetwork { get; set; } = true;

    /// <summary>The name this had before 2028.0.4, when only the gateway was trusted.</summary>
    [Obsolete("Use TrustContainerNetwork: the container's whole network is trusted, not only its gateway.")]
    public bool TrustContainerGateway
    {
        get => TrustContainerNetwork;
        set => TrustContainerNetwork = value;
    }

    /// <summary>More trusted networks, e.g. "10.89.0.0/24". Also read from <c>Devity:ForwardedHeaders:KnownNetworks</c>
    /// (a comma-separated string or a list).</summary>
    public IList<string> KnownNetworks { get; set; } = [];

    /// <summary>More trusted proxies.</summary>
    public IList<IPAddress> KnownProxies { get; set; } = [];
}

public sealed class DevitySecurityHeadersOptions
{
    /// <summary>Add the headers below. Each is added only when the response does not already have it, except
    /// <see cref="ContentSecurityPolicy"/>.</summary>
    public bool Enabled { get; set; } = true;

    public string? ContentTypeOptions { get; set; } = "nosniff";

    public string? ReferrerPolicy { get; set; } = "strict-origin-when-cross-origin";

    public string? PermissionsPolicy { get; set; } = "camera=(), microphone=(), geolocation=(), payment=()";

    /// <summary><c>null</c> for an app that is meant to be framed (Compex). Devity is then the only source of this
    /// header: antiforgery's own X-Frame-Options (on every page with a form) is switched off.</summary>
    public string? FrameOptions { get; set; } = "SAMEORIGIN";

    /// <summary>None by default: a CSP is per app. When set, it replaces any Content-Security-Policy already on the
    /// response (Blazor's interactive server rendering adds "frame-ancestors 'self'").</summary>
    public string? ContentSecurityPolicy { get; set; }
}

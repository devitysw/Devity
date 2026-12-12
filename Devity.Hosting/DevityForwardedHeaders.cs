using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using IPNetwork = System.Net.IPNetwork;

namespace Devity.Hosting;

/// <summary>
/// Which proxies' X-Forwarded-For and X-Forwarded-Proto to trust. In order: loopback and the Unix socket (the
/// framework's default; covers the apps Fleet runs on the VPS behind nginx); inside a container, the container
/// network's default gateway (rootless Podman or Docker: the host's nginx reaches a published port through it);
/// and the networks in <c>Devity:ForwardedHeaders:KnownNetworks</c> or <see cref="DevityForwardedHeadersOptions"/>.
/// </summary>
public static class DevityForwardedHeaders
{
    public const string KnownNetworksKey = "Devity:ForwardedHeaders:KnownNetworks";

    internal static void Configure(
        IServiceCollection services,
        IConfiguration configuration,
        DevityForwardedHeadersOptions options,
        DevityDefaultsState state)
    {
        var networks = new List<IPNetwork>();
        var proxies = new List<IPAddress>(options.KnownProxies);
        var trusted = new List<string> { "loopback", "Unix socket" };

        foreach (var network in options.KnownNetworks.Concat(ReadNetworks(configuration)))
        {
            networks.Add(IPNetwork.Parse(network.Trim()));
            trusted.Add(network.Trim());
        }

        trusted.AddRange(proxies.Select(proxy => proxy.ToString()));

        if (options.TrustContainerGateway && IsInContainer() && ReadDefaultGateway() is { } gateway)
        {
            proxies.Add(gateway);
            trusted.Add($"{gateway} (container gateway)");
        }

        services.Configure<ForwardedHeadersOptions>(forwarded =>
        {
            forwarded.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            if (options.TrustAllProxies)
            {
                forwarded.KnownIPNetworks.Clear();
                forwarded.KnownProxies.Clear();
                return;
            }

            foreach (var network in networks)
            {
                forwarded.KnownIPNetworks.Add(network);
            }

            foreach (var proxy in proxies)
            {
                forwarded.KnownProxies.Add(proxy);
            }
        });

        state.StartupMessages.Add((LogLevel.Information, options.TrustAllProxies
            ? "Forwarded headers: trusting every proxy."
            : $"Forwarded headers: trusting {string.Join(", ", trusted)}."));
    }

    private static IEnumerable<string> ReadNetworks(IConfiguration configuration)
    {
        var section = configuration.GetSection(KnownNetworksKey);
        if (!string.IsNullOrWhiteSpace(section.Value))
        {
            return section.Value.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries);
        }

        return section.GetChildren().Select(child => child.Value).OfType<string>().Where(v => v.Length > 0);
    }

    /// <summary>Whether this process runs in a container (the official .NET images set
    /// <c>DOTNET_RUNNING_IN_CONTAINER</c>; Podman and Docker leave a marker file).</summary>
    public static bool IsInContainer() =>
        string.Equals(Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER"), "true", StringComparison.OrdinalIgnoreCase)
        || File.Exists("/run/.containerenv")
        || File.Exists("/.dockerenv");

    private static IPAddress? ReadDefaultGateway()
    {
        try
        {
            return File.Exists("/proc/net/route") ? ParseDefaultGateway(File.ReadAllText("/proc/net/route")) : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The default route's gateway from the text of <c>/proc/net/route</c>, whose addresses are
    /// little-endian hex.</summary>
    public static IPAddress? ParseDefaultGateway(string procNetRoute)
    {
        foreach (var line in procNetRoute.Split('\n').Skip(1))
        {
            var columns = line.Split(['\t', ' '], StringSplitOptions.RemoveEmptyEntries);
            if (columns.Length < 3 || columns[1] != "00000000")
            {
                continue;
            }

            if (!uint.TryParse(columns[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var value)
                || value == 0)
            {
                continue;
            }

            return new IPAddress([(byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24)]);
        }

        return null;
    }
}

/// <summary>Warns once when a request carries X-Forwarded-For from an address that is not trusted, so a proxy
/// that the app does not know about shows up in the log instead of silently breaking client IPs and https.</summary>
internal sealed class UntrustedForwardedHeadersWarning(RequestDelegate next, ILogger<UntrustedForwardedHeadersWarning> logger)
{
    private int warned;

    public Task InvokeAsync(HttpContext context)
    {
        // ForwardedHeadersMiddleware moves what it applied to X-Original-For; a header left alone was not trusted.
        var headers = context.Request.Headers;
        if (headers.ContainsKey(ForwardedHeadersDefaults.XForwardedForHeaderName)
            && !headers.ContainsKey(ForwardedHeadersDefaults.XOriginalForHeaderName)
            && Interlocked.Exchange(ref warned, 1) == 0)
        {
            logger.LogWarning(
                "A request came with X-Forwarded-For from {RemoteAddress}, which is not a trusted proxy, so the "
                + "header was ignored. If that is your reverse proxy, add its network to {Key}.",
                context.Connection.RemoteIpAddress,
                DevityForwardedHeaders.KnownNetworksKey);
        }

        return next(context);
    }
}

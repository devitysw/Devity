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
/// framework's default; covers the apps Fleet runs on the VPS behind nginx); inside a container, the container's
/// own network (the host's nginx reaches a published port through it: from the gateway under Docker, from the
/// rootless network namespace's own address on the bridge under rootless Podman); and the networks in <c>Devity:ForwardedHeaders:KnownNetworks</c> or <see cref="DevityForwardedHeadersOptions"/>.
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

        if (options.TrustContainerNetwork && IsInContainer() && ReadProcNetRoute() is { } route)
        {
            var containerNetworks = ParseContainerNetworks(route);
            foreach (var network in containerNetworks)
            {
                networks.Add(network);
                trusted.Add($"{network} (container network)");
            }

            // No connected route to read the network from: at least the gateway, as before.
            if (containerNetworks.Count == 0 && ParseDefaultGateway(route) is { } gateway)
            {
                proxies.Add(gateway);
                trusted.Add($"{gateway} (container gateway)");
            }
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

    private static string? ReadProcNetRoute()
    {
        try
        {
            return File.Exists("/proc/net/route") ? File.ReadAllText("/proc/net/route") : null;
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
    public static IPAddress? ParseDefaultGateway(string procNetRoute) =>
        ReadRoutes(procNetRoute).Where(r => r.Destination == 0 && r.Gateway != 0)
            .Select(r => ToAddress(r.Gateway)).FirstOrDefault();

    /// <summary>
    /// The networks the container is directly connected to on the default route's interface, from the text of
    /// <c>/proc/net/route</c>: its own bridge network, e.g. 10.89.0.0/24. Only the host's own plumbing (the gateway,
    /// rootless Podman's port relay) and the containers on that network can send from it.
    /// </summary>
    public static IReadOnlyList<IPNetwork> ParseContainerNetworks(string procNetRoute)
    {
        var routes = ReadRoutes(procNetRoute).ToList();
        var defaultInterface = routes.FirstOrDefault(r => r.Destination == 0 && r.Gateway != 0).Interface;
        if (defaultInterface is null)
        {
            return [];
        }

        var networks = new List<IPNetwork>();
        foreach (var route in routes)
        {
            if (route.Interface != defaultInterface || route.Destination == 0 || route.Gateway != 0
                || PrefixLength(route.Mask) is not { } prefix || prefix < 8)
            {
                continue;
            }

            var network = new IPNetwork(ToAddress(route.Destination), prefix);
            if (!networks.Contains(network))
            {
                networks.Add(network);
            }
        }

        return networks;
    }

    private static IEnumerable<(string Interface, uint Destination, uint Gateway, uint Mask)> ReadRoutes(string procNetRoute)
    {
        foreach (var line in procNetRoute.Split('\n').Skip(1))
        {
            var columns = line.Split(['\t', ' '], StringSplitOptions.RemoveEmptyEntries);
            if (columns.Length < 8
                || !uint.TryParse(columns[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var destination)
                || !uint.TryParse(columns[2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var gateway)
                || !uint.TryParse(columns[7], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var mask))
            {
                continue;
            }

            yield return (columns[0], destination, gateway, mask);
        }
    }

    private static IPAddress ToAddress(uint value) =>
        new([(byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24)]);

    /// <summary>The prefix length of a little-endian hex mask, or null when its bits are not contiguous.</summary>
    private static int? PrefixLength(uint littleEndianMask)
    {
        var mask = System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(littleEndianMask);
        var prefix = System.Numerics.BitOperations.PopCount(mask);
        return prefix == 0 || mask == uint.MaxValue << (32 - prefix) ? prefix : null;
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

using System.Reflection;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Options;
using Nexlo.Client;

namespace Devity.Hosting;

/// <summary>
/// One call for what every Devity app sets up the same way: Nexlo, /healthz, forwarded headers, Data Protection,
/// error and status code pages, cookies, localization, Blazor circuit options, security headers, logging and the
/// shutdown timeout. See <see cref="DevityDefaultsOptions"/> for each part and how to switch it off.
/// <code>
/// builder.AddDevityDefaults&lt;ApplicationDbContext&gt;(o => o.ApplicationName = "Nexlo.Web");
/// // the app's own services
/// var app = builder.Build();
/// await app.MigrateDatabaseAsync&lt;ApplicationDbContext&gt;();
/// app.UseDevityDefaults();
/// // the app's own middleware and endpoints
/// </code>
/// </summary>
public static class DevityDefaultsExtensions
{
    /// <summary>The Nexlo host every app reports to, unless configuration says otherwise.</summary>
    public const string DefaultNexloHostUrl = "https://nexlo.devity.sk";

    /// <summary>For an app with an EF Core database: adds the database health check, keeps Data Protection keys in
    /// it when <typeparamref name="TContext"/> implements <see cref="IDataProtectionKeyContext"/>.</summary>
    public static WebApplicationBuilder AddDevityDefaults<TContext>(
        this WebApplicationBuilder builder,
        Action<DevityDefaultsOptions>? configure = null)
        where TContext : DbContext
    {
        return AddDevityDefaults(builder, typeof(TContext), configure);
    }

    /// <summary>For an app without EF Core: no database health check, and Data Protection keys go to
    /// <see cref="DevityDefaultsOptions.DataProtectionKeysPath"/>.</summary>
    public static WebApplicationBuilder AddDevityDefaults(
        this WebApplicationBuilder builder,
        Action<DevityDefaultsOptions>? configure = null)
    {
        return AddDevityDefaults(builder, null, configure);
    }

    private static WebApplicationBuilder AddDevityDefaults(
        WebApplicationBuilder builder,
        Type? contextType,
        Action<DevityDefaultsOptions>? configure)
    {
        var options = new DevityDefaultsOptions();
        configure?.Invoke(options);
        var services = builder.Services;
        var environment = builder.Environment;
        var state = new DevityDefaultsState(options, contextType);
        services.AddSingleton(state);

        if (options.Nexlo)
        {
            AddNexlo(builder, options, state);
        }

        if (options.HealthChecks)
        {
            services.TryAddSingleton<LiveInstance>();
            services.TryAddSingleton<OwnServer>();
            var healthChecks = services.AddHealthChecks();
            services.TryAddSingleton<DevitySetupCheck>();
            healthChecks.AddCheck<DevitySetupCheck>(DevitySetupCheck.Name);
            if (contextType is not null)
            {
                typeof(HostingExtensions)
                    .GetMethod(nameof(HostingExtensions.AddDevityDatabaseCheck))!
                    .MakeGenericMethod(contextType)
                    .Invoke(null, [healthChecks]);
            }
        }

        if (options.ForwardedHeaders.Enabled)
        {
            DevityForwardedHeaders.Configure(services, builder.Configuration, options.ForwardedHeaders, state);
        }

        if (options.DataProtection)
        {
            AddDataProtection(builder, options, contextType, state);
        }

        if (options.Cookies)
        {
            AddCookies(services, environment, options);
        }

        if (options.SecurityHeaders.Enabled)
        {
            // Devity sends X-Frame-Options itself (SecurityHeaders.FrameOptions), so antiforgery must not: it adds
            // SAMEORIGIN to every page with a form, which an app meant to be framed (FrameOptions = null) or one
            // that asked for DENY would otherwise get anyway.
            services.Configure<AntiforgeryOptions>(antiforgery => antiforgery.SuppressXFrameOptionsHeader = true);
        }

        if (options.Cultures is { Count: > 0 } cultures)
        {
            services.AddLocalization();
            services.Configure<RequestLocalizationOptions>(localization =>
            {
                localization.SetDefaultCulture(cultures[0])
                    .AddSupportedCultures([.. cultures])
                    .AddSupportedUICultures([.. cultures]);
                localization.RequestCultureProviders =
                [
                    new CookieRequestCultureProvider
                    {
                        CookieName = options.CultureCookieName ?? CookieRequestCultureProvider.DefaultCookieName,
                    },
                    new AcceptLanguageHeaderRequestCultureProvider(),
                ];
            });
        }

        if (options.Blazor)
        {
            services.Configure<CircuitOptions>(circuit => circuit.DetailedErrors = environment.IsDevelopment());
        }

        if (options.Logging)
        {
            ConfigureLogging(builder);
        }

        if (options.ShutdownTimeout is { } shutdownTimeout)
        {
            services.Configure<HostOptions>(host => host.ShutdownTimeout = shutdownTimeout);
        }

        if (options.WarnAboutSecretsInFiles && !environment.IsDevelopment()
            && builder.Configuration is IConfigurationRoot root)
        {
            state.SecretsInFiles.AddRange(SecretsInFiles.Find(root));
        }

        return builder;
    }

    /// <summary>
    /// The middleware every app starts its pipeline with, in this order: forwarded headers, security headers, the
    /// exception handler and HSTS (outside Development), the https redirect (when the app serves https itself), status
    /// code pages (outside the API paths), request localization; and maps /healthz. Call it first, right after <c>Build()</c> and the migration.
    /// </summary>
    public static WebApplication UseDevityDefaults(this WebApplication app)
    {
        var state = app.Services.GetService<DevityDefaultsState>()
            ?? throw new InvalidOperationException("Call builder.AddDevityDefaults() before app.UseDevityDefaults().");
        var options = state.Options;
        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Devity.Hosting.Defaults");
        state.LogStartup(logger);

        if (options.ForwardedHeaders.Enabled)
        {
            app.UseForwardedHeaders();
            app.UseMiddleware<UntrustedForwardedHeadersWarning>();
        }

        if (options.SecurityHeaders.Enabled)
        {
            var headers = options.SecurityHeaders;
            app.Use((context, next) =>
            {
                context.Response.OnStarting(() =>
                {
                    var responseHeaders = context.Response.Headers;
                    AddIfMissing(responseHeaders, "X-Content-Type-Options", headers.ContentTypeOptions);
                    AddIfMissing(responseHeaders, "Referrer-Policy", headers.ReferrerPolicy);
                    AddIfMissing(responseHeaders, "Permissions-Policy", headers.PermissionsPolicy);
                    AddIfMissing(responseHeaders, "X-Frame-Options", headers.FrameOptions);
                    // Configured on purpose, so it replaces the framework's own "frame-ancestors 'self'" (interactive
                    // server rendering sends that one).
                    if (!string.IsNullOrEmpty(headers.ContentSecurityPolicy))
                    {
                        responseHeaders.ContentSecurityPolicy = headers.ContentSecurityPolicy;
                    }
                    return Task.CompletedTask;
                });
                return next(context);
            });
        }

        if (options.ErrorPath is { } errorPath && !app.Environment.IsDevelopment())
        {
            app.UseExceptionHandler(errorPath, createScopeForErrors: true);
        }

        if (options.Hsts && !app.Environment.IsDevelopment())
        {
            app.UseHsts();
        }

        if (options.HttpsRedirection)
        {
            UseHttpsRedirectionWhenServed(app);
        }

        if (options.NotFoundPath is { } notFoundPath)
        {
            var apiPrefixes = options.ApiPathPrefixes.Select(prefix => new PathString(prefix.TrimEnd('/'))).ToArray();
            // Not UseWhen: re-execution in a branch finds no endpoint, since the branch has no routing of its own.
            app.UseStatusCodePagesWithReExecute(notFoundPath, createScopeForStatusCodePages: true);
            app.Use((context, next) =>
            {
                if (IsApiPath(context.Request.Path, apiPrefixes)
                    && context.Features.Get<IStatusCodePagesFeature>() is { } statusCodePages)
                {
                    statusCodePages.Enabled = false;
                }

                return next(context);
            });
        }

        if (options.Cultures is { Count: > 0 })
        {
            app.UseRequestLocalization();
        }

        if (options.HealthChecks)
        {
            app.MapDevityHealthChecks();

            // The endpoints exist once the app runs: say then, not only when /healthz is asked.
            app.Lifetime.ApplicationStarted.Register(() =>
            {
                var problems = app.Services.GetRequiredService<DevitySetupCheck>().Problems;
                foreach (var problem in problems)
                {
                    logger.Log(
                        app.Environment.IsDevelopment() ? LogLevel.Warning : LogLevel.Critical,
                        "Not ready for production, so /healthz reports unhealthy outside Development: {Problem}",
                        problem);
                }
            });
        }

        return app;
    }

    /// <summary>Applies pending migrations of <typeparamref name="TContext"/> (through
    /// <see cref="IDbContextFactory{TContext}"/> when registered, else the context itself), so seeders can run after
    /// it. Both are resolved in a scope, so a factory registered as scoped works too (Development validates scopes and
    /// would refuse one from the root provider). For SQLite it first creates the database file's folder.</summary>
    public static async Task MigrateDatabaseAsync<TContext>(this IHost app, CancellationToken cancellationToken = default)
        where TContext : DbContext
    {
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var factory = services.GetService<IDbContextFactory<TContext>>();
        await using var db = factory is not null
            ? await factory.CreateDbContextAsync(cancellationToken)
            : null;
        var database = (db ?? services.GetRequiredService<TContext>()).Database;

        if (SqliteFolder(database.ProviderName, database.GetConnectionString()) is { } folder)
        {
            Directory.CreateDirectory(folder);
        }

        await database.MigrateAsync(cancellationToken);
    }

    /// <summary>The folder of a SQLite database file, which SQLite does not create itself: <c>null</c> for another
    /// provider, an in-memory database or a <c>file:</c> URI.</summary>
    internal static string? SqliteFolder(string? providerName, string? connectionString)
    {
        if (providerName != "Microsoft.EntityFrameworkCore.Sqlite" || string.IsNullOrEmpty(connectionString))
        {
            return null;
        }

        var builder = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = connectionString };
        string? dataSource = null;
        foreach (var key in new[] { "Data Source", "DataSource", "Filename" })
        {
            if (builder.TryGetValue(key, out var value) && value is string { Length: > 0 } text)
            {
                dataSource = text;
                break;
            }
        }

        if (dataSource is null
            || dataSource == ":memory:"
            || dataSource.StartsWith("file:", StringComparison.OrdinalIgnoreCase)
            || (builder.TryGetValue("Mode", out var mode) && string.Equals(mode as string, "Memory", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        var folder = Path.GetDirectoryName(Path.GetFullPath(dataSource));
        return string.IsNullOrEmpty(folder) ? null : folder;
    }

    /// <summary>
    /// The framework's redirect, run only when it can find an https port: otherwise it does nothing but log a
    /// warning on the first plain-http request. The server's addresses are known once it listens, so this is decided
    /// on the first request.
    /// </summary>
    private static void UseHttpsRedirectionWhenServed(WebApplication app)
    {
        var servesHttps = new Lazy<bool>(() => ServesHttps(app.Services, app.Configuration));
        var healthPath = new PathString(HostingExtensions.HealthPath);
        app.UseWhen(
            context => !context.Request.IsHttps
                && !context.Request.Path.StartsWithSegments(healthPath, StringComparison.OrdinalIgnoreCase)
                && servesHttps.Value,
            branch => branch.UseHttpsRedirection());
    }

    internal static bool ServesHttps(IServiceProvider services, IConfiguration configuration)
    {
        if (services.GetService<IOptions<HttpsRedirectionOptions>>()?.Value.HttpsPort is not null
            || HasPort(configuration["HTTPS_PORT"])
            || HasPort(configuration["ANCM_HTTPS_PORT"])
            || HasPort(configuration["https_port"]))
        {
            return true;
        }

        var addresses = services.GetService<IServer>()?.Features.Get<IServerAddressesFeature>()?.Addresses;
        return addresses?.Any(address => address.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) == true;

        static bool HasPort(string? value) => int.TryParse(value, out var port) && port > 0;
    }

    internal static bool IsApiPath(PathString path, IReadOnlyList<PathString> apiPrefixes)
    {
        foreach (var prefix in apiPrefixes)
        {
            if (path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static void AddIfMissing(IHeaderDictionary headers, string name, string? value)
    {
        if (!string.IsNullOrEmpty(value) && !headers.ContainsKey(name))
        {
            headers[name] = value;
        }
    }

    private static void AddNexlo(WebApplicationBuilder builder, DevityDefaultsOptions options, DevityDefaultsState state)
    {
        var section = builder.Configuration.GetSection("Nexlo:Client");
        if (string.IsNullOrEmpty(section["ApiKey"]))
        {
            section = builder.Configuration.GetSection("Nexlo");
        }

        if (string.IsNullOrEmpty(section["ApiKey"]))
        {
            state.StartupMessages.Add((LogLevel.Information,
                "Nexlo reporting is off: no Nexlo:ApiKey is configured."));
            return;
        }

        var version = DefaultVersion();
        builder.Services.AddNexloExceptionReporting(nexlo =>
        {
            nexlo.HostUrl = DefaultNexloHostUrl;
            nexlo.Version = version;
            section.Bind(nexlo);
            options.ConfigureNexlo?.Invoke(nexlo);
        });
    }

    internal static string? DefaultVersion()
    {
        var informational = Assembly.GetEntryAssembly()
            ?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (informational is null)
        {
            return null;
        }

        var plus = informational.IndexOf('+');
        return plus < 0 ? informational : informational[..plus];
    }

    private static void AddDataProtection(
        WebApplicationBuilder builder,
        DevityDefaultsOptions options,
        Type? contextType,
        DevityDefaultsState state)
    {
        var dataProtection = builder.Services.AddDataProtection()
            .SetApplicationName(options.ApplicationName ?? builder.Environment.ApplicationName);

        if (contextType is not null && typeof(IDataProtectionKeyContext).IsAssignableFrom(contextType))
        {
            typeof(EntityFrameworkCoreDataProtectionExtensions)
                .GetMethod(nameof(EntityFrameworkCoreDataProtectionExtensions.PersistKeysToDbContext))!
                .MakeGenericMethod(contextType)
                .Invoke(null, [dataProtection]);
            state.DataProtectionKeys = $"the database ({contextType.Name})";
        }
        else if (options.DataProtectionKeysPath is { } path)
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(path));
            state.DataProtectionKeys = path;
        }
        else if (!builder.Environment.IsDevelopment())
        {
            throw new InvalidOperationException(
                "Data Protection keys would stay in this process, so every deploy signs everyone out and the two "
                + "blue/green copies cannot read each other's cookies. Implement IDataProtectionKeyContext on the "
                + "DbContext, set DataProtectionKeysPath, or set DataProtection = false and configure it yourself.");
        }
    }

    private static void AddCookies(IServiceCollection services, IHostEnvironment environment, DevityDefaultsOptions options)
    {
        var secure = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
        var prefix = options.CookiePrefix;

        services.ConfigureAll<CookieAuthenticationOptions>(cookie =>
        {
            cookie.Cookie.HttpOnly = true;
            cookie.Cookie.SameSite = SameSiteMode.Lax;
            cookie.Cookie.SecurePolicy = secure;
        });

        if (prefix is not null)
        {
            // PostConfigure: Identity names its external cookie itself, in a Configure registered after this one.
            services.PostConfigure<CookieAuthenticationOptions>("Identity.Application", c => c.Cookie.Name = $"{prefix}.Auth");
            services.PostConfigure<CookieAuthenticationOptions>(
                CookieAuthenticationDefaults.AuthenticationScheme, c => c.Cookie.Name = $"{prefix}.Auth");
            services.PostConfigure<CookieAuthenticationOptions>("Identity.External", c => c.Cookie.Name = $"{prefix}.External");
        }

        // The antiforgery cookie keeps the framework's SecurePolicy: with Always, antiforgery throws on every plain-http
        // request (a health monitor calling the port directly, a proxy without X-Forwarded-Proto), a 500 on each page.
        if (prefix is not null)
        {
            services.Configure<AntiforgeryOptions>(antiforgery => antiforgery.Cookie.Name = $"{prefix}.Antiforgery");
        }
    }

    private static void ConfigureLogging(WebApplicationBuilder builder)
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("JOURNAL_STREAM")))
        {
            // One line per entry with a <priority> prefix journald understands; journald adds the timestamp.
            builder.Logging.AddSystemdConsole(console => console.IncludeScopes = false);
        }
        else if (DevityForwardedHeaders.IsInContainer())
        {
            builder.Logging.AddSimpleConsole(console =>
            {
                console.SingleLine = true;
                console.IncludeScopes = false;
                console.ColorBehavior = LoggerColorBehavior.Disabled;
                console.UseUtcTimestamp = true;
                console.TimestampFormat = "yyyy-MM-ddTHH:mm:ss.fffZ ";
            });
        }
    }
}

/// <summary>What <c>AddDevityDefaults</c> decided, for <c>UseDevityDefaults</c> and its startup log.</summary>
internal sealed class DevityDefaultsState(DevityDefaultsOptions options, Type? contextType)
{
    public DevityDefaultsOptions Options { get; } = options;

    public Type? ContextType { get; } = contextType;

    public string? DataProtectionKeys { get; set; }

    public List<(LogLevel Level, string Message)> StartupMessages { get; } = [];

    public List<string> SecretsInFiles { get; } = [];

    private bool logged;

    public void LogStartup(ILogger logger)
    {
        if (logged)
        {
            return;
        }

        logged = true;
        foreach (var (level, message) in StartupMessages)
        {
            logger.Log(level, "{Message}", message);
        }

        if (DataProtectionKeys is not null)
        {
            logger.LogInformation("Data Protection keys are kept in {Location}.", DataProtectionKeys);
        }

        foreach (var key in SecretsInFiles)
        {
            logger.LogWarning(
                "The secret {Key} comes from an appsettings file. Keep secrets in the environment (Fleet's encrypted "
                + "environment file) or user secrets, not in the repository.",
                key);
        }
    }
}

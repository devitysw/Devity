using Devity.NETCore.MailKit.Extensions;
using Devity.NETCore.MailKit.Infrastructure.Internal;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Devity.Mailing;

public static class ServiceCollectionExtensions
{
    /// <summary>The SMTP port of a local mail catcher such as Mailpit (https://mailpit.axllent.org).</summary>
    public const int DevelopmentSmtpPort = 1025;

    /// <summary>
    /// Registers <typeparamref name="T"/> with the mail server from the <c>Email</c> section
    /// (<see cref="MailKitOptions"/>).
    /// <para>
    /// In Development, when <c>Email:Server</c> is not set, mail goes to a local mail catcher on
    /// <c>localhost:1025</c> (Mailpit, smtp4dev, ...) without TLS or a login, so a fresh clone sends
    /// mail without any credentials and nothing leaves the machine. Set <c>Email:Server</c> (for
    /// example <c>Email__Server</c> in the environment) to send through a real server instead.
    /// Elsewhere every setting is required (Server, Port, Security, Account, Password, SenderName,
    /// SenderEmail) and Security must be true: startup fails, naming what is missing, rather than
    /// the first mail failing or going out without TLS.
    /// </para>
    /// </summary>
    public static IServiceCollection AddDevityMailing<T>(
        this IServiceCollection services,
        ConfigurationManager configuration
    )
        where T : CommonMailService
    {
        var emailSection = configuration.GetSection("Email");
        var isDevelopment = string.Equals(
            configuration["environment"],
            "Development",
            StringComparison.OrdinalIgnoreCase
        );

        if (!isDevelopment)
            RequireProductionSettings(emailSection);

        var emailOptions =
            emailSection.Get<MailKitOptions>() ?? new MailKitOptions();

        if (isDevelopment && string.IsNullOrWhiteSpace(emailOptions.Server))
            UseDevelopmentMailCatcher(emailOptions);

        return services.AddDevityMailing<T>(emailOptions);
    }

    public static IServiceCollection AddDevityMailing<T>(
        this IServiceCollection services,
        MailKitOptions mailKitOptions
    )
        where T : CommonMailService =>
        services.AddScoped<T>().AddMailKit(options => options.UseMailKit(mailKitOptions));

    /// <summary>The <c>Email</c> settings required outside Development (<c>Email__Server</c>, ... in the environment).</summary>
    public static readonly IReadOnlyList<string> RequiredSettings =
    [
        "Server",
        "Port",
        "Security",
        "Account",
        "Password",
        "SenderName",
        "SenderEmail",
    ];

    /// <summary>
    /// Outside Development: every setting is set and Security is true. One error names everything
    /// that is wrong, so a new server is configured in one go.
    /// </summary>
    internal static void RequireProductionSettings(IConfigurationSection email)
    {
        var problems = RequiredSettings
            .Where(name => string.IsNullOrWhiteSpace(email[name]))
            .Select(name => $"Email__{name} is not set")
            .ToList();

        if (
            !string.IsNullOrWhiteSpace(email["Security"])
            && !(bool.TryParse(email["Security"], out var security) && security)
        )
            problems.Add("Email__Security must be true: without TLS the password crosses the network in plain text");

        if (
            !string.IsNullOrWhiteSpace(email["Port"])
            && !(int.TryParse(email["Port"], out var port) && port is > 0 and < 65536)
        )
            problems.Add("Email__Port is not a port number");

        if (problems.Count > 0)
            throw new Exception(
                "Mail is not configured: "
                    + string.Join("; ", problems)
                    + ". Outside Development every Email setting comes from the environment. "
                    + "In Development, leave Email:Server unset to send to Mailpit on localhost:1025."
            );
    }

    /// <summary>
    /// Points <paramref name="options"/> at a local mail catcher on <c>localhost:1025</c>: no TLS,
    /// no login. The sender keeps its configured name and address (a placeholder address when
    /// none is set).
    /// </summary>
    internal static void UseDevelopmentMailCatcher(MailKitOptions options)
    {
        options.Server = "localhost";
        options.Port = DevelopmentSmtpPort;
        options.Security = false;
        options.Account = null;
        options.Password = null;

        if (string.IsNullOrWhiteSpace(options.SenderEmail))
            options.SenderEmail = "app@localhost";
    }
}

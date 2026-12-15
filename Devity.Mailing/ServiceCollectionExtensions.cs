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
    /// Elsewhere <c>Email:Server</c> and <c>Email:SenderEmail</c> are required.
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

        if (!emailSection.Exists() && !isDevelopment)
            throw new Exception(
                "Missing Email section in the configuration (Email:Server, Email:Port, Email:SenderEmail, ...)."
            );

        var emailOptions =
            emailSection.Get<MailKitOptions>() ?? new MailKitOptions();

        if (string.IsNullOrWhiteSpace(emailOptions.Server))
        {
            if (!isDevelopment)
                throw new Exception(
                    "Email:Server is not set. Outside Development it must name the SMTP server "
                        + "(Email__Server in the environment)."
                );

            UseDevelopmentMailCatcher(emailOptions);
        }
        else if (!isDevelopment && string.IsNullOrWhiteSpace(emailOptions.SenderEmail))
        {
            throw new Exception(
                "Email:SenderEmail is not set. Outside Development it must name the address mail is sent from "
                    + "(Email__SenderEmail in the environment, next to Email__Account)."
            );
        }

        return services.AddDevityMailing<T>(emailOptions);
    }

    public static IServiceCollection AddDevityMailing<T>(
        this IServiceCollection services,
        MailKitOptions mailKitOptions
    )
        where T : CommonMailService =>
        services.AddScoped<T>().AddMailKit(options => options.UseMailKit(mailKitOptions));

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

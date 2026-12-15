using Devity.Mailing;
using Devity.NETCore.MailKit.Core;
using Devity.NETCore.MailKit.Infrastructure.Internal;
using Devity.NETCore.MailKit;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Devity.Tests.Mailing;

public class AddDevityMailingTest
{
    private sealed class TestMailService(IEmailService emailService)
        : CommonMailService(emailService, "Test | -TITLE-");

    private static MailKitOptions Register(string environment, Dictionary<string, string?> settings)
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = environment }
        );
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Services.AddDevityMailing<TestMailService>(builder.Configuration);

        using var provider = builder.Services.BuildServiceProvider();
        return provider.GetRequiredService<IMailKitProvider>().Options;
    }

    [Test]
    public void Development_without_a_server_uses_the_local_mail_catcher()
    {
        var options = Register(
            "Development",
            new()
            {
                ["Email:SenderName"] = "My App",
                ["Email:SenderEmail"] = "app@example.com",
                ["Email:Port"] = "465",
                ["Email:Security"] = "true",
                ["Email:Account"] = "app@example.com",
                ["Email:Password"] = "secret",
            }
        );

        Assert.Multiple(() =>
        {
            Assert.That(options.Server, Is.EqualTo("localhost"));
            Assert.That(options.Port, Is.EqualTo(ServiceCollectionExtensions.DevelopmentSmtpPort));
            Assert.That(options.Security, Is.False);
            Assert.That(options.Account, Is.Null);
            Assert.That(options.Password, Is.Null);
            Assert.That(options.SenderName, Is.EqualTo("My App"));
            Assert.That(options.SenderEmail, Is.EqualTo("app@example.com"));
        });
    }

    [Test]
    public void Development_without_an_Email_section_still_registers()
    {
        var options = Register("Development", new());

        Assert.Multiple(() =>
        {
            Assert.That(options.Server, Is.EqualTo("localhost"));
            Assert.That(options.Port, Is.EqualTo(1025));
            Assert.That(options.SenderEmail, Is.EqualTo("app@localhost"));
        });
    }

    [Test]
    public void Development_with_a_server_keeps_it()
    {
        var options = Register(
            "Development",
            new()
            {
                ["Email:Server"] = "smtp.example.com",
                ["Email:Port"] = "587",
                ["Email:Account"] = "a",
                ["Email:Password"] = "b",
            }
        );

        Assert.Multiple(() =>
        {
            Assert.That(options.Server, Is.EqualTo("smtp.example.com"));
            Assert.That(options.Port, Is.EqualTo(587));
            Assert.That(options.Password, Is.EqualTo("b"));
        });
    }

    private static Dictionary<string, string?> Production(params string[] without)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Email:Server"] = "smtp.example.com",
            ["Email:Port"] = "465",
            ["Email:Security"] = "true",
            ["Email:Account"] = "app@example.com",
            ["Email:Password"] = "secret",
            ["Email:SenderName"] = "My App",
            ["Email:SenderEmail"] = "app@example.com",
        };
        foreach (var name in without)
            settings.Remove($"Email:{name}");
        return settings;
    }

    [Test]
    public void Production_with_every_setting_registers()
    {
        var options = Register("Production", Production());

        Assert.Multiple(() =>
        {
            Assert.That(options.Server, Is.EqualTo("smtp.example.com"));
            Assert.That(options.Port, Is.EqualTo(465));
            Assert.That(options.Security, Is.True);
            Assert.That(options.SenderName, Is.EqualTo("My App"));
        });
    }

    [TestCase("Server")]
    [TestCase("Port")]
    [TestCase("Security")]
    [TestCase("Account")]
    [TestCase("Password")]
    [TestCase("SenderName")]
    [TestCase("SenderEmail")]
    public void Production_without_a_setting_fails_at_startup(string name)
    {
        var error = Assert.Throws<Exception>(() => Register("Production", Production(name)));
        Assert.That(error!.Message, Does.Contain($"Email__{name} is not set"));
    }

    [Test]
    public void Production_names_everything_missing_at_once()
    {
        var error = Assert.Throws<Exception>(() => Register("Production", new()));
        foreach (var name in ServiceCollectionExtensions.RequiredSettings)
            Assert.That(error!.Message, Does.Contain($"Email__{name}"));
    }

    [Test]
    public void Production_without_TLS_fails_at_startup()
    {
        var settings = Production();
        settings["Email:Security"] = "false";

        var error = Assert.Throws<Exception>(() => Register("Production", settings));
        Assert.That(error!.Message, Does.Contain("Email__Security must be true"));
    }

    [Test]
    public void Production_with_a_bad_port_fails_at_startup()
    {
        var settings = Production();
        settings["Email:Port"] = "smtp";

        var error = Assert.Throws<Exception>(() => Register("Production", settings));
        Assert.That(error!.Message, Does.Contain("Email__Port is not a port number"));
    }
}

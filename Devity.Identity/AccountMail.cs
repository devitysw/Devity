using System.Text.Encodings.Web;
using Devity.Extensions.Templates;
using Devity.Mailing;
using Devity.NETCore.MailKit.Core;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Devity.Identity;

/// <summary>
/// The account e-mails. The links are plain, not HTML-encoded: a template must encode them (<c>DevityTemplate.AddKey</c> does).
/// </summary>
public interface IAccountMail<TUser>
    where TUser : class
{
    Task SendConfirmationAsync(TUser user, string email, string link);
    Task SendEmailChangeAsync(TUser user, string newEmail, string link);
    Task SendPasswordResetAsync(TUser user, string email, string link);
}

/// <summary>
/// Sends the account e-mails through the app's <see cref="IAccountMail{TUser}"/>, else its
/// <see cref="IEmailSender{TUser}"/>. A failed send is logged and reported to the page, never thrown.
/// </summary>
public sealed class AccountMailer<TUser>(IServiceProvider services, ILogger<AccountMailer<TUser>> logger)
    where TUser : class
{
    private readonly IAccountMail<TUser>? _mail =
        services.GetService<IAccountMail<TUser>>()
        ?? (services.GetService<IEmailSender<TUser>>() is { } sender ? new EmailSenderMail(sender) : null);

    /// <summary>Whether the app can send e-mail at all. When it can't, the pages don't offer what needs one.</summary>
    public bool Available => _mail is not null;

    public Task<bool> SendConfirmationAsync(TUser user, string email, string link) =>
        TryAsync("confirmation", mail => mail.SendConfirmationAsync(user, email, link));

    public Task<bool> SendEmailChangeAsync(TUser user, string newEmail, string link) =>
        TryAsync("e-mail change", mail => mail.SendEmailChangeAsync(user, newEmail, link));

    public Task<bool> SendPasswordResetAsync(TUser user, string email, string link) =>
        TryAsync("password reset", mail => mail.SendPasswordResetAsync(user, email, link));

    private async Task<bool> TryAsync(string what, Func<IAccountMail<TUser>, Task> send)
    {
        if (_mail is null)
            return false;

        try
        {
            await send(_mail);
            return true;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Sending the {Mail} e-mail failed.", what);
            return false;
        }
    }

    /// <summary>ASP.NET Core's own interface, whose links are HTML-encoded by convention.</summary>
    private sealed class EmailSenderMail(IEmailSender<TUser> sender) : IAccountMail<TUser>
    {
        public Task SendConfirmationAsync(TUser user, string email, string link) =>
            sender.SendConfirmationLinkAsync(user, email, HtmlEncoder.Default.Encode(link));

        public Task SendEmailChangeAsync(TUser user, string newEmail, string link) =>
            sender.SendConfirmationLinkAsync(user, newEmail, HtmlEncoder.Default.Encode(link));

        public Task SendPasswordResetAsync(TUser user, string email, string link) =>
            sender.SendPasswordResetLinkAsync(user, email, HtmlEncoder.Default.Encode(link));
    }
}

/// <summary>The built-in e-mails, in the language of the account pages: <c>AddDevityAccountMail</c>.</summary>
public sealed class DevityAccountMail<TUser>(IEmailService emailService, DevityIdentityOptions options, AccountTexts texts)
    : CommonMailService(emailService, $"{TITLE_KEY} - {options.AppName}"), IAccountMail<TUser>
    where TUser : class
{
    private const string Html = """
        <!DOCTYPE html>
        <html lang="{LANGUAGE}">
        <head><meta charset="utf-8"><title>{TITLE}</title></head>
        <body style="font-family: sans-serif; line-height: 1.5;">
          <p>{TEXT}</p>
          <p><a href="{LINK}">{ACTION}</a></p>
          <p style="color: #666;">{IGNORE}</p>
          <p>{APP}</p>
        </body>
        </html>
        """;

    public Task SendConfirmationAsync(TUser user, string email, string link) =>
        SendAsync(email, link, "Confirm your email", "Please confirm the email address of your account.", "Confirm email");

    public Task SendEmailChangeAsync(TUser user, string newEmail, string link) =>
        SendAsync(newEmail, link, "Confirm your new email", "Please confirm that you want to use this email address for your account.", "Confirm email");

    public Task SendPasswordResetAsync(TUser user, string email, string link) =>
        SendAsync(email, link, "Reset your password", "Somebody asked to reset the password of your account.", "Choose a new password");

    private Task SendAsync(string email, string link, string title, string text, string action) =>
        SendEmailAsync(new DevityEmail(email, texts[title], DevityTemplate.FromHtml(Html)
            .AddKey("{LANGUAGE}", texts.Language)
            .AddKey("{TITLE}", texts[title])
            .AddKey("{TEXT}", texts[text])
            .AddKey("{ACTION}", texts[action])
            .AddKey("{IGNORE}", texts["If this wasn't you, you can ignore this email."])
            .AddKey("{APP}", options.AppName)
            .AddKey("{LINK}", link)));
}

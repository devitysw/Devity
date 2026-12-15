# Devity.Mailing

`Devity.Mailing` provides a base service for sending template-based emails and a DI registration helper built on top of `Devity.NETCore.MailKit`.

## Installation

```powershell
Install-Package Devity.Mailing
```

## Dependencies

This package expects:

- `Devity.Extensions` templates for email body generation
- `Devity.NETCore.MailKit` for the underlying mail transport

## Main Types

- `CommonMailService`: base class for your app-specific mail service
- `DevityEmail`: email payload with recipient, subject fragment, template, and attachments
- `AddDevityMailing<T>()`: DI registration helper

## Create a mail service

Derive your own service from `CommonMailService`.

```csharp
using Devity.Extensions.Templates;
using Devity.Mailing;
using Devity.NETCore.MailKit.Core;

public sealed class AppMailService : CommonMailService
{
    public AppMailService(IEmailService emailService)
        : base(emailService, "My App | -TITLE-")
    {
    }

    public Task SendWelcomeEmailAsync(string emailAddress, string firstName)
    {
        var template = new DevityTemplate("Templates/welcome.html")
            .AddKey("-FIRSTNAME-", firstName);

        var email = new DevityEmail(emailAddress, "Welcome", template);

        return SendEmailAsync(email);
    }
}
```

`subjectFormat` must contain `-TITLE-`, because `CommonMailService` replaces that token with `DevityEmail.SubjectMessage`.

## Register in DI

### With `appsettings.json`

```csharp
builder.Services.AddDevityMailing<AppMailService>(builder.Configuration);
```

The package expects an `Email` configuration section in `MailKitOptions` format. Keep the account
and password out of `appsettings.json`: give them to the server in the environment
(`Email__Server`, `Email__Account`, `Email__Password`, ...).

### In Development: a local mail catcher, no credentials

In Development, when `Email:Server` is not set, mail goes to `localhost:1025` without TLS or a login:
the SMTP port of a local mail catcher such as [Mailpit](https://mailpit.axllent.org), which keeps every
message in a web inbox at http://localhost:8025 and delivers nothing. A fresh clone sends mail with no
secrets, to any address, and never reaches a real mailbox.

```powershell
winget install axllent.mailpit
mailpit
```

To send through a real server in Development (to check how a message looks in Gmail, say), set
`Email:Server` and its login, for example with `dotnet user-secrets`, never in the repository.
Outside Development every setting below is required and `Security` must be `true`. Startup fails with one
error that names everything missing, rather than the first mail failing or going out without TLS. `SenderName` belongs in
`appsettings.json`; the server, its login and the sender address come from the environment
(`Email__Server`, `Email__SenderEmail`, ...), so the mailbox and the address it sends as change in one place.
With `Security`, port 465 uses TLS from the first byte and any other port requires STARTTLS; a server
without it, or with a certificate that does not validate, is refused rather than sent the password.

```json
{
  "Email": {
    "Server": "smtp.example.com",
    "Port": 465,
    "SenderName": "My App",
    "SenderEmail": "noreply@example.com",
    "Account": "smtp-user",
    "Password": "smtp-password",
    "Security": true
  }
}
```

### With explicit options

```csharp
using Devity.NETCore.MailKit.Infrastructure.Internal;

builder.Services.AddDevityMailing<AppMailService>(new MailKitOptions
{
    Server = "smtp.example.com",
    Port = 587,
    SenderName = "My App",
    SenderEmail = "noreply@example.com",
    Account = "smtp-user",
    Password = "smtp-password",
    Security = true
});
```

## Attachments

`DevityEmail` supports chained attachment registration.

```csharp
var email = new DevityEmail("user@example.com", "Invoice", template)
    .AddAttachment("/tmp/invoice.pdf");
```

## Multipart (HTML + plain-text) emails

`SendEmailAsync` sends HTML-only. For a `multipart/alternative` message with both an HTML and a
plain-text body, call `SendMultipartEmailAsync` from your derived service instead - it still uses
`DevityEmail.Template` for the HTML part, plus a separate plain-text string:

```csharp
public Task SendWelcomeEmailAsync(string emailAddress, string firstName)
{
    var template = new DevityTemplate("Templates/welcome.html")
        .AddKey("-FIRSTNAME-", firstName);

    var email = new DevityEmail(emailAddress, "Welcome", template);
    var plainText = $"Welcome, {firstName}!";

    return SendMultipartEmailAsync(email, plainText);
}
```

An overload accepting a `MailKitOptions` (in place of the app's configured mail service) is
available too, mirroring `SendEmailAsync`'s per-tenant-SMTP overload.

Both overloads take an optional `extraHeaders` (`IDictionary<string, string>`) for setting raw
message headers - e.g. RFC 8058 one-click unsubscribe:

```csharp
var headers = new Dictionary<string, string>
{
    ["List-Unsubscribe"] = "<https://example.com/unsubscribe/abc123>",
    ["List-Unsubscribe-Post"] = "List-Unsubscribe=One-Click"
};

return SendMultipartEmailAsync(email, plainText, extraHeaders: headers);
```

## Template usage

Email bodies are rendered with `DevityTemplate.PopulateTemplate()`. See [`../Devity.Extensions/README.md`](../Devity.Extensions/README.md) for the full template API.

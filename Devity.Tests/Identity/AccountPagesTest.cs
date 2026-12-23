using System.Net;
using System.Text.Json;
using Devity.Identity;
using Devity.IdentityTest;
using Microsoft.AspNetCore.Identity;

namespace Devity.Tests.Identity;

/// <summary>Every account flow over HTTP, against the sample app. Each test has its own copy of the app and its database.</summary>
[Parallelizable(ParallelScope.All)]
public class AccountPagesTest
{
    private const string Email = "user@example.test";

    private static Dictionary<string, string> Registration(string email = "new@example.test") => new()
    {
        ["Input.Email"] = email,
        ["Input.Password"] = SampleApp.Password,
        ["Input.ConfirmPassword"] = SampleApp.Password,
        ["Input.FullName"] = "New User",
        ["Input.AcceptTerms"] = "true",
    };

    // ---- Login

    [Test]
    public async Task Login_SignsIn_AndReturnsToThePage()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = app.Open();

        await browser.GoAsync("/Account/Manage/Email");
        Assert.That(browser.Path, Is.EqualTo("/Account/Login"));

        await browser.SubmitAsync("login", new() { ["Input.Email"] = Email, ["Input.Password"] = SampleApp.Password });
        Assert.That(browser.Path, Is.EqualTo("/Account/Manage/Email"));
    }

    [Test]
    public async Task Login_WithAWrongPassword_SaysSo_AndLocksAfterFiveTries()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = app.Open();
        await browser.GoAsync("/Account/Login");

        for (var i = 0; i < 4; i++)
        {
            await browser.SubmitAsync("login", new() { ["Input.Email"] = Email, ["Input.Password"] = "wrong" });
            Assert.That(browser.Alert, Is.EqualTo("Invalid login attempt."));
        }

        await browser.SubmitAsync("login", new() { ["Input.Email"] = Email, ["Input.Password"] = "wrong" });
        Assert.That(browser.Path, Is.EqualTo("/Account/Lockout"));

        await browser.GoAsync("/Account/Login");
        await browser.SubmitAsync("login", new() { ["Input.Email"] = Email, ["Input.Password"] = SampleApp.Password });
        Assert.That(browser.Path, Is.EqualTo("/Account/Lockout"), "The right password doesn't help while locked.");
    }

    [Test]
    public async Task Login_LockoutCanBeTurnedOff()
    {
        using var app = new SampleApp(o => o.LockoutOnFailure = false);
        await app.AddUserAsync();
        var browser = app.Open();
        await browser.GoAsync("/Account/Login");

        for (var i = 0; i < 7; i++)
            await browser.SubmitAsync("login", new() { ["Input.Email"] = Email, ["Input.Password"] = "wrong" });

        Assert.That(browser.Alert, Is.EqualTo("Invalid login attempt."));
    }

    [TestCase("//evil.example/x")]
    [TestCase("https://evil.example/x")]
    [TestCase("/\\evil.example")]
    [TestCase("\\\\evil.example")]
    [TestCase("https://localhost.evil.example/")]
    [TestCase("javascript:alert(1)")]
    public async Task Login_NeverLeavesTheApp(string returnUrl)
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = app.Open();

        await browser.GoAsync($"/Account/Login?ReturnUrl={Uri.EscapeDataString(returnUrl)}");
        await browser.SubmitAsync("login", new() { ["Input.Email"] = Email, ["Input.Password"] = SampleApp.Password });

        Assert.That(browser.Path, Is.EqualTo("/"), string.Join(" ", browser.Redirects));
        Assert.That(browser.Redirects, Has.None.Contains("evil"));
    }

    [Test]
    public async Task Login_ReadsADoubleSlashAfterItsOwnAddress_AsAPageOfTheApp()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = app.Open();
        await browser.GoAsync("/Account/Login?ReturnUrl=" + Uri.EscapeDataString("https://localhost//evil.example"));
        await browser.SubmitAsync("login", new() { ["Input.Email"] = Email, ["Input.Password"] = SampleApp.Password });

        Assert.That(browser.Url.ToString(), Is.EqualTo("https://localhost/evil.example"));
    }

    [Test]
    public async Task Login_WithAnEmptyForm_NamesTheFields()
    {
        using var app = new SampleApp();
        var browser = app.Open();
        await browser.GoAsync("/Account/Login");
        await browser.SubmitAsync("login");

        Assert.That(browser.Errors, Is.EqualTo(new[] { "The Email field is required.", "The Password field is required." }));
    }

    [Test]
    public async Task Login_WithAnUnconfirmedAddress_IsRefused()
    {
        using var app = new SampleApp();
        await app.AddUserAsync(confirmed: false);
        var browser = app.Open();
        await browser.GoAsync("/Account/Login");
        await browser.SubmitAsync("login", new() { ["Input.Email"] = Email, ["Input.Password"] = SampleApp.Password });

        Assert.That(browser.Alert, Is.EqualTo("Invalid login attempt."));
    }

    [Test]
    public async Task Logout_SignsOut()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = await app.LogInAsync();
        Assert.That(browser.Page.QuerySelector("#user")?.TextContent, Is.EqualTo(Email));

        await browser.SubmitAsync(browser.Page.Forms.Single());
        Assert.That(browser.Page.QuerySelector("#user"), Is.Null);
    }

    [TestCase(null, "~/")]
    [TestCase("", "~/")]
    [TestCase("lists/1?a=b", "~/lists/1?a=b")]
    [TestCase("/lists", "~/lists")]
    [TestCase("//evil.example", "~/evil.example")]
    [TestCase("https://evil.example", "~/")]
    [TestCase("/\\evil.example", "~/")]
    public void Logout_OnlyReturnsToTheApp(string? url, string expected) =>
        Assert.That(DevityIdentityEndpoints.LocalUrl(url), Is.EqualTo(expected));

    // ---- Registration

    [Test]
    public async Task Register_SendsALink_ThatConfirmsTheAccount_AndLeadsBack()
    {
        using var app = new SampleApp();
        var browser = app.Open();
        await browser.GoAsync("/Account/Register?ReturnUrl=Account%2FManage%2FEmail");
        await browser.SubmitAsync("register", Registration());

        Assert.That(browser.Path, Is.EqualTo("/Account/RegisterConfirmation"), browser.Text);
        Assert.That((await app.FindAsync("new@example.test"))!.FullName, Is.EqualTo("New User"));
        var sent = app.Mail!.Messages.Single();
        Assert.That(sent, Has.Property("Kind").EqualTo("confirmation").And.Property("To").EqualTo("new@example.test"));

        await browser.GoAsync(sent.Link);
        Assert.That(browser.Path, Is.EqualTo("/Account/Login"));
        Assert.That(browser.Alert, Is.EqualTo("Thank you for confirming your email."));

        await browser.SubmitAsync("login", new() { ["Input.Email"] = "new@example.test", ["Input.Password"] = SampleApp.Password });
        Assert.That(browser.Path, Is.EqualTo("/Account/Manage/Email"));
    }

    [Test]
    public async Task Register_ChecksTheAppsOwnFields()
    {
        using var app = new SampleApp();
        var browser = app.Open();
        await browser.GoAsync("/Account/Register");
        var fields = Registration();
        fields["Input.FullName"] = "";
        fields.Remove("Input.AcceptTerms");
        fields["Input.ConfirmPassword"] = "different1";
        await browser.SubmitAsync("register", fields);

        Assert.That(browser.Errors, Is.EquivalentTo(new[] { "The passwords do not match.", "The Full name field is required.", "Please accept the terms." }));
        Assert.That(await app.FindAsync("new@example.test"), Is.Null);
    }

    [Test]
    public async Task Register_ShowsIdentitysOwnPasswordRules()
    {
        using var app = new SampleApp();
        var browser = app.Open();
        await browser.GoAsync("/Account/Register");
        Assert.That(browser.Text, Does.Contain("At least 8 characters"));

        var fields = Registration();
        fields["Input.Password"] = fields["Input.ConfirmPassword"] = "short";
        await browser.SubmitAsync("register", fields);

        Assert.That(browser.Alert, Is.EqualTo("The password must have at least 8 characters. The password must have a digit."));
    }

    [Test]
    public async Task Register_CanBeRefusedByTheApp()
    {
        using var app = new SampleApp();
        var browser = app.Open();
        await browser.GoAsync("/Account/Register");
        await browser.SubmitAsync("register", Registration("me@refused.test"));

        Assert.That(browser.Alert, Is.EqualTo("This address can't register."));
        Assert.That(await app.FindAsync("me@refused.test"), Is.Null);
    }

    [Test]
    public async Task Register_WhenClosed_MakesNoAccount()
    {
        using var closed = new SampleApp(o => o.RegistrationOpen = false);
        var browser = closed.Open();

        await browser.GoAsync("/Account/Login");
        Assert.That(browser.Page.QuerySelector("a[href^='Account/Register']"), Is.Null);

        await browser.GoAsync("/Account/Register");
        Assert.That(browser.Text, Does.Contain("Registration is closed."));
        Assert.That(browser.Page.QuerySelector("form"), Is.Null);
    }

    [Test]
    public async Task Register_WhenTheMailFails_SaysSo_AndTheLinkCanBeSentAgain()
    {
        using var app = new SampleApp();
        app.Mail!.Broken = true;
        var browser = app.Open();
        await browser.GoAsync("/Account/Register");
        await browser.SubmitAsync("register", Registration());
        Assert.That(browser.Alert, Does.StartWith("Your account was created, but the confirmation email could not be sent."));

        app.Mail.Broken = false;
        await browser.GoAsync("/Account/ResendEmailConfirmation");
        await browser.SubmitAsync("resend-email-confirmation", new() { ["Input.Email"] = "new@example.test" });
        await browser.GoAsync(app.Mail.Messages.Single().Link);
        Assert.That((await app.FindAsync("new@example.test"))!.EmailConfirmed, Is.True);
    }

    [Test]
    public async Task RegisterConfirmation_ShowsTheLinkOnlyInDevelopmentWithoutMail()
    {
        foreach (var (mail, environment, shown) in new[] { (false, "Development", true), (true, "Development", false) })
        {
            using var app = new SampleApp(mail: mail, environment: environment);
            await app.AddUserAsync(confirmed: false);
            var browser = app.Open();
            await browser.GoAsync($"/Account/RegisterConfirmation?email={Email}");
            Assert.That(browser.Page.QuerySelector("a[href*='ConfirmEmail?']"), shown ? Is.Not.Null : Is.Null);
        }

        // Elsewhere, with accounts that must be confirmed, an app without mail doesn't start.
        using var production = new SampleApp(mail: false, environment: "Production");
        Assert.That(() => production.Open(), Throws.InvalidOperationException.With.Message.Contains("can't send e-mail"));
    }

    [Test]
    public async Task RegisterConfirmation_InProductionWithoutMail_ShowsNoLink()
    {
        using var app = new SampleApp(o => o.Identity.SignIn.RequireConfirmedAccount = false, mail: false, environment: "Production");
        await app.AddUserAsync(confirmed: false);
        var browser = app.Open();
        await browser.GoAsync($"/Account/RegisterConfirmation?email={Email}");

        Assert.That(browser.Status, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(browser.Page.QuerySelector("a[href*='ConfirmEmail?']"), Is.Null);
    }

    [TestCase("/Account/ConfirmEmail?userId=1&code=!!!")]
    [TestCase("/Account/ConfirmEmail?userId=1&code=YWJj")]
    [TestCase("/Account/ConfirmEmail?userId=99&code=YWJj")]
    [TestCase("/Account/ConfirmEmailChange?userId=1&email=x@example.test&code=YWJj")]
    [TestCase("/Account/ConfirmEmailChange?userId=1")]
    public async Task DamagedLinks_AreExplained(string url)
    {
        using var app = new SampleApp();
        await app.AddUserAsync(confirmed: false);
        var browser = app.Open();
        await browser.GoAsync(url);

        Assert.That(browser.Alert, Is.EqualTo("This confirmation link is not valid or has expired."));
    }

    // ---- Forgotten password

    [Test]
    public async Task ForgotPassword_SendsALink_ThatSetsANewPassword()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = app.Open();
        await browser.GoAsync("/Account/ForgotPassword");
        await browser.SubmitAsync("forgot-password", new() { ["Input.Email"] = Email });
        Assert.That(browser.Path, Is.EqualTo("/Account/ForgotPasswordConfirmation"));

        await browser.GoAsync(app.Mail!.Messages.Single().Link);
        await browser.SubmitAsync("reset-password", new()
        {
            ["Input.Email"] = Email, ["Input.Password"] = "another2horse", ["Input.ConfirmPassword"] = "another2horse",
        });
        Assert.That(browser.Path, Is.EqualTo("/Account/ResetPasswordConfirmation"), browser.Text);
        await app.LogInAsync(password: "another2horse");
    }

    [Test]
    public async Task ForgotPassword_AnswersTheSameForAnUnknownAddress()
    {
        using var app = new SampleApp();
        var browser = app.Open();
        await browser.GoAsync("/Account/ForgotPassword");
        await browser.SubmitAsync("forgot-password", new() { ["Input.Email"] = "nobody@example.test" });

        Assert.That(browser.Path, Is.EqualTo("/Account/ForgotPasswordConfirmation"));
        Assert.That(app.Mail!.Messages, Is.Empty);
    }

    [Test]
    public async Task WithoutMail_NothingThatNeedsItIsOffered()
    {
        using var app = new SampleApp(mail: false);
        await app.AddUserAsync();
        var browser = app.Open();
        await browser.GoAsync("/Account/Login");
        Assert.That(browser.Page.QuerySelector("a[href='Account/ForgotPassword']"), Is.Null);

        await browser.GoAsync("/Account/ForgotPassword");
        Assert.That(browser.Page.QuerySelector("form"), Is.Null);

        browser = await app.LogInAsync();
        await browser.GoAsync("/Account/Manage/Email");
        Assert.That(browser.Page.QuerySelector("[name='Input.NewEmail']"), Is.Null);
    }

    [Test]
    public async Task Links_UseThePublicOrigin()
    {
        using var app = new SampleApp(o => o.PublicOrigin = "https://sample.example/");
        await app.AddUserAsync();
        var browser = app.Open();
        await browser.GoAsync("/Account/ForgotPassword");
        await browser.SubmitAsync("forgot-password", new() { ["Input.Email"] = Email });

        Assert.That(app.Mail!.Messages.Single().Link, Does.StartWith("https://sample.example/Account/ResetPassword?code="));
    }

    // ---- Account settings

    [Test]
    public async Task Profile_SavesAndRemovesThePhoneNumber()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = await app.LogInAsync();

        await browser.GoAsync("/Account/Manage");
        await browser.SubmitAsync("profile", new() { ["Input.PhoneNumber"] = "+421 900 123 456" });
        Assert.That(browser.Alert, Is.EqualTo("Your profile has been updated."));
        Assert.That((await app.FindAsync(Email))!.PhoneNumber, Is.EqualTo("+421 900 123 456"));

        await browser.SubmitAsync("profile", new() { ["Input.PhoneNumber"] = "" });
        Assert.That((await app.FindAsync(Email))!.PhoneNumber, Is.Null);
    }

    [Test]
    public async Task ChangeEmail_NeedsTheLink_AndKeepsTheLoginWorking()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = await app.LogInAsync();
        await browser.GoAsync("/Account/Manage/Email");
        await browser.SubmitAsync("change-email", new() { ["Input.NewEmail"] = "changed@example.test" });

        Assert.That(await app.FindAsync(Email), Is.Not.Null, "Nothing changes before the link is opened.");
        var sent = app.Mail!.Messages.Single();
        Assert.That(sent, Has.Property("Kind").EqualTo("change").And.Property("To").EqualTo("changed@example.test"));

        await browser.GoAsync(sent.Link);
        Assert.That(browser.Alert, Is.EqualTo("Your email address has been changed."));
        await browser.GoAsync("/Account/Manage/Email");
        Assert.That(browser.Path, Is.EqualTo("/Account/Manage/Email"), "Still signed in.");
        await app.LogInAsync("changed@example.test");
    }

    [Test]
    public async Task ChangeEmail_LeavesAUserNameThatIsNotTheAddress()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        await app.WithUsersAsync(async users => await users.SetUserNameAsync((await users.FindByEmailAsync(Email))!, "nick"));
        var code = await app.WithUsersAsync(async users => await users.GenerateChangeEmailTokenAsync((await users.FindByEmailAsync(Email))!, "b@example.test"));

        await app.Open().GoAsync($"/Account/ConfirmEmailChange?userId=1&email=b@example.test&code={AccountLinks.Encode(code)}");

        Assert.That((await app.FindAsync("b@example.test"))!.UserName, Is.EqualTo("nick"));
    }

    [Test]
    public async Task SendVerification_SendsToTheUnconfirmedAddress()
    {
        using var app = new SampleApp(o => o.Identity.SignIn.RequireConfirmedAccount = false);
        await app.AddUserAsync(confirmed: false);
        var browser = await app.LogInAsync();
        await browser.GoAsync("/Account/Manage/Email");
        await browser.SubmitAsync("send-verification");

        await browser.GoAsync(app.Mail!.Messages.Single().Link);
        Assert.That((await app.FindAsync(Email))!.EmailConfirmed, Is.True);
        Assert.That(browser.Path, Is.EqualTo("/Account/Manage/Email"));
    }

    [Test]
    public async Task ChangePassword_ChangesIt_AndKeepsThisBrowserSignedIn()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = await app.LogInAsync();
        await browser.GoAsync("/Account/Manage/ChangePassword");

        await browser.SubmitAsync("change-password", new()
        {
            ["Input.OldPassword"] = "wrong", ["Input.NewPassword"] = "another2horse", ["Input.ConfirmPassword"] = "another2horse",
        });
        Assert.That(browser.Alert, Is.EqualTo("Incorrect password."));

        await browser.SubmitAsync("change-password", new()
        {
            ["Input.OldPassword"] = SampleApp.Password, ["Input.NewPassword"] = "another2horse", ["Input.ConfirmPassword"] = "another2horse",
        });
        Assert.That(browser.Alert, Is.EqualTo("Your password has been changed."));
        Assert.That(browser.Path, Is.EqualTo("/Account/Manage/ChangePassword"));
        await app.LogInAsync(password: "another2horse");
    }

    [Test]
    public async Task PersonalData_CanBeDownloaded()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = await app.LogInAsync();
        await browser.GoAsync("/Account/Manage/PersonalData");
        await browser.SubmitAsync(browser.Page.Forms.Single(form => form.GetAttribute("action") == "Account/Manage/DownloadPersonalData"));

        Assert.That(browser.Headers.ContentDisposition!.FileName, Is.EqualTo("PersonalData.json"));
        var data = JsonSerializer.Deserialize<Dictionary<string, string>>(browser.Body)!;
        Assert.That(data["Email"], Is.EqualTo(Email));
        Assert.That(data["FullName"], Is.EqualTo("Test User"));
    }

    [Test]
    public async Task DeletePersonalData_NeedsThePassword_ThenDeletesTheAccount()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = await app.LogInAsync();
        await browser.GoAsync("/Account/Manage/DeletePersonalData");

        await browser.SubmitAsync("delete-user", new() { ["Input.Password"] = "wrong" });
        Assert.That(browser.Alert, Is.EqualTo("Incorrect password."));
        Assert.That(await app.FindAsync(Email), Is.Not.Null);

        await browser.SubmitAsync("delete-user", new() { ["Input.Password"] = SampleApp.Password });
        Assert.That(browser.Path, Is.EqualTo("/"));
        Assert.That(browser.Page.QuerySelector("#user"), Is.Null);
        Assert.That(await app.FindAsync(Email), Is.Null);
    }

    [Test]
    public async Task ADeletedUsersCookie_LeadsToLogin()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = await app.LogInAsync();
        await app.WithUsersAsync(async users => await users.DeleteAsync((await users.FindByEmailAsync(Email))!));

        foreach (var page in new[] { "", "/Email", "/ChangePassword", "/SetPassword", "/TwoFactorAuthentication", "/EnableAuthenticator", "/ResetAuthenticator",
                                     "/Disable2fa", "/GenerateRecoveryCodes", "/ExternalLogins", "/Passkeys", "/RenamePasskey/x", "/PersonalData", "/DeletePersonalData" })
        {
            await browser.GoAsync("/Account/Manage" + page);
            Assert.That(browser.Path, Is.EqualTo("/Account/InvalidUser"), page);
            Assert.That(browser.Alert, Does.StartWith("Your account could not be loaded."));
        }
    }

    // ---- Two-factor authentication

    [Test]
    public async Task TwoFactor_WholeLifeOfIt()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = await app.LogInAsync();

        // Turn it on.
        await browser.GoAsync("/Account/Manage/EnableAuthenticator");
        Assert.That(browser.Page.QuerySelector(".qr-code svg"), Is.Not.Null);
        var key = browser.Page.QuerySelector("main code")!.TextContent;
        await browser.SubmitAsync("send-code", new() { ["Input.Code"] = "000000" });
        Assert.That(browser.Alert, Is.EqualTo("The verification code is not valid."));
        await browser.SubmitAsync("send-code", new() { ["Input.Code"] = Totp.Code(key) });
        var codes = browser.Page.QuerySelectorAll(".recovery-codes code").Select(e => e.TextContent).ToArray();
        Assert.That(codes, Has.Length.EqualTo(10), browser.Text);

        // Log in with a code, and have this device remembered.
        var second = app.Open();
        await second.GoAsync("/Account/Login?ReturnUrl=Account%2FManage%2FEmail");
        await second.SubmitAsync("login", new() { ["Input.Email"] = Email, ["Input.Password"] = SampleApp.Password });
        Assert.That(second.Path, Is.EqualTo("/Account/LoginWith2fa"));
        await second.SubmitAsync("login-with-2fa", new() { ["Input.TwoFactorCode"] = "000000" });
        Assert.That(second.Alert, Is.EqualTo("Invalid authenticator code."));
        await second.SubmitAsync("login-with-2fa", new() { ["Input.TwoFactorCode"] = Totp.Code(key), ["Input.RememberMachine"] = "true" });
        Assert.That(second.Path, Is.EqualTo("/Account/Manage/Email"));
        await second.GoAsync("/Account/Manage/TwoFactorAuthentication");
        await second.SubmitAsync("forget-browser");
        Assert.That(second.Alert, Does.StartWith("This browser is forgotten."));

        // Log in with a recovery code, once.
        foreach (var works in new[] { true, false })
        {
            var third = app.Open();
            await third.GoAsync("/Account/Login");
            await third.SubmitAsync("login", new() { ["Input.Email"] = Email, ["Input.Password"] = SampleApp.Password });
            await third.GoAsync(third.Page.QuerySelector("a[href*='LoginWithRecoveryCode']")!.GetAttribute("href")!.Insert(0, "/"));
            await third.SubmitAsync("login-with-recovery-code", new() { ["Input.RecoveryCode"] = codes[0] });
            Assert.That(third.Path, Is.EqualTo(works ? "/" : "/Account/LoginWithRecoveryCode"));
        }

        // New recovery codes, then off again.
        await browser.GoAsync("/Account/Manage/GenerateRecoveryCodes");
        await browser.SubmitAsync("generate-recovery-codes");
        Assert.That(browser.Page.QuerySelectorAll(".recovery-codes code").Select(e => e.TextContent), Has.No.Member(codes[1]).And.Exactly(10).Items);
        await browser.GoAsync("/Account/Manage/Disable2fa");
        await browser.SubmitAsync("disable-2fa");
        Assert.That(browser.Alert, Is.EqualTo("Two-factor authentication is off."));
        await app.LogInAsync();

        // A reset gives a new key.
        await browser.GoAsync("/Account/Manage/ResetAuthenticator");
        await browser.SubmitAsync("reset-authenticator");
        Assert.That(browser.Path, Is.EqualTo("/Account/Manage/EnableAuthenticator"));
        Assert.That(browser.Page.QuerySelector("main code")!.TextContent, Is.Not.EqualTo(key));
    }

    [TestCase("/Account/LoginWith2fa")]
    [TestCase("/Account/LoginWithRecoveryCode")]
    public async Task TwoFactorPages_WithoutThePasswordStep_LeadToLogin(string url)
    {
        using var app = new SampleApp();
        var browser = app.Open();
        await browser.GoAsync(url);
        Assert.That(browser.Path, Is.EqualTo("/Account/Login"));
    }

    [TestCase("/Account/Manage/Disable2fa")]
    [TestCase("/Account/Manage/GenerateRecoveryCodes")]
    public async Task TwoFactorPages_WhileItIsOff_LeadToItsPage(string url)
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = await app.LogInAsync();
        await browser.GoAsync(url);
        Assert.That(browser.Path, Is.EqualTo("/Account/Manage/TwoFactorAuthentication"));
    }

    // ---- Passkeys (the prompt itself needs a real browser)

    [Test]
    public async Task Passkeys_CanBeRenamedAndDeleted()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        await app.WithUsersAsync(async users => await users.AddOrUpdatePasskeyAsync((await users.FindByEmailAsync(Email))!,
            new UserPasskeyInfo([1, 2, 3], [4], DateTimeOffset.UtcNow, 0, null, true, false, false, [], [])));
        var browser = await app.LogInAsync();
        await browser.GoAsync("/Account/Manage/Passkeys");
        Assert.That(browser.Text, Does.Contain("Unnamed passkey"));

        await browser.SubmitAsync("update-passkey-AQID", new() { ["Action"] = "rename" });
        Assert.That(browser.Path, Is.EqualTo("/Account/Manage/RenamePasskey/AQID"), "The template's form still works.");
        await browser.GoAsync("/Account/Manage/Passkeys");
        await browser.GoAsync("/" + browser.Page.QuerySelector("a[href*='RenamePasskey']")!.GetAttribute("href"));
        await browser.SubmitAsync("rename-passkey", new() { ["Input.Name"] = "My phone" });
        Assert.That(browser.Alert, Is.EqualTo("The passkey was saved."));
        Assert.That(browser.Text, Does.Contain("My phone"));

        await browser.SubmitAsync("update-passkey-AQID");
        Assert.That(browser.Text, Does.Contain("You have no passkeys yet."));

        await browser.GoAsync("/Account/Manage/RenamePasskey/AQID");
        Assert.That(browser.Alert, Is.EqualTo("The passkey was not found."));
    }

    [Test]
    public async Task Passkeys_PageHasWhatTheScriptNeeds_AndTheOptionsAnswer()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = await app.LogInAsync();
        await browser.GoAsync("/Account/Manage/Passkeys");

        var form = browser.Form("add-passkey");
        var element = form.QuerySelector("passkey-submit[operation=Create][name=Input]")!;
        Assert.That(form.QuerySelector("button[name=__passkeySubmit]"), Is.Not.Null);
        Assert.That(element.GetAttribute("request-token-name"), Is.EqualTo("RequestVerificationToken"));

        await browser.SubmitAsync("add-passkey", new() { ["Input.Error"] = "No passkey was provided by the authenticator." });
        Assert.That(browser.Alert, Is.EqualTo("No passkey was provided by the authenticator."));
    }

    [Test]
    public async Task Passkeys_AtTheLimit_SaySo_AndOfferNoMore()
    {
        using var app = new SampleApp(o => o.MaxPasskeys = 1);
        await app.AddUserAsync();
        await app.WithUsersAsync(async users => await users.AddOrUpdatePasskeyAsync((await users.FindByEmailAsync(Email))!,
            new UserPasskeyInfo([1, 2, 3], [4], DateTimeOffset.UtcNow, 0, null, true, false, false, [], [])));
        var browser = await app.LogInAsync();
        await browser.GoAsync("/Account/Manage/Passkeys");

        Assert.That(browser.Alert, Does.StartWith("You can't have more passkeys."));
        Assert.That(browser.Page.QuerySelector("passkey-submit"), Is.Null);
    }

    [Test]
    public async Task Passkeys_WhenOff_AreNowhere()
    {
        using var app = new SampleApp(o => o.Passkeys = false);
        await app.AddUserAsync();
        var browser = app.Open();
        await browser.GoAsync("/Account/Login");
        Assert.That(browser.Page.QuerySelector("passkey-submit"), Is.Null);

        browser = await app.LogInAsync();
        foreach (var page in new[] { "Passkeys", "RenamePasskey/AQID" })
        {
            await browser.GoAsync("/Account/Manage/" + page);
            Assert.That(browser.Status, Is.EqualTo(HttpStatusCode.NotFound), page);
        }
    }

    // ---- External logins

    [Test]
    public async Task ExternalLogin_MakesAnAccount_SetsAPassword_AndCanBeRemovedAndAdded()
    {
        using var app = new SampleApp(o => o.Identity.SignIn.RequireConfirmedAccount = false, externalLogin: true);
        var browser = app.Open();
        async Task LogInWithProviderAsync()
        {
            await browser.GoAsync("/Account/Login?ReturnUrl=Account%2FManage%2FExternalLogins");
            await browser.SubmitAsync(browser.Page.Forms.Single(form => form.GetAttribute("action") == "Account/PerformExternalLogin"), new() { ["provider"] = "Fake" });
        }

        await LogInWithProviderAsync();
        Assert.That(browser.Path, Is.EqualTo("/Account/ExternalLogin"));
        Assert.That(browser.Page.QuerySelector("[name='Input.Email']")!.GetAttribute("value"), Is.EqualTo("external@example.test"));
        await browser.SubmitAsync("confirmation", new() { ["Input.FullName"] = "External User", ["Input.AcceptTerms"] = "true" });
        Assert.That(browser.Path, Is.EqualTo("/Account/Manage/ExternalLogins"), browser.Text);
        Assert.That(browser.Page.QuerySelector("form button.danger"), Is.Null, "The only way to log in can't be removed.");

        await browser.GoAsync("/Account/Manage/ChangePassword");
        Assert.That(browser.Path, Is.EqualTo("/Account/Manage/SetPassword"));
        await browser.SubmitAsync("set-password", new() { ["Input.NewPassword"] = SampleApp.Password, ["Input.ConfirmPassword"] = SampleApp.Password });
        Assert.That(browser.Alert, Is.EqualTo("Your password has been set."));

        await browser.GoAsync("/Account/Manage/ExternalLogins");
        await browser.SubmitAsync("remove-login-Fake");
        Assert.That(browser.Alert, Is.EqualTo("The external login was removed."));
        await browser.SubmitAsync(browser.Page.Forms.Single(form => form.GetAttribute("action") == "Account/Manage/LinkExternalLogin"), new() { ["provider"] = "Fake" });
        Assert.That(browser.Alert, Is.EqualTo("The external login was added."));

        browser = app.Open();
        await LogInWithProviderAsync();
        Assert.That(browser.Path, Is.EqualTo("/Account/Manage/ExternalLogins"), "Straight in the next time.");
    }

    [Test]
    public async Task ExternalLogin_WhenRegistrationIsClosed_MakesNoAccount()
    {
        using var app = new SampleApp(o => o.RegistrationOpen = false, externalLogin: true);
        var browser = app.Open();
        await browser.GoAsync("/Account/Login");
        await browser.SubmitAsync(browser.Page.Forms.Single(form => form.GetAttribute("action") == "Account/PerformExternalLogin"), new() { ["provider"] = "Fake" });

        Assert.That(browser.Path, Is.EqualTo("/Account/Login"));
        Assert.That(browser.Alert, Is.EqualTo("Registration is closed."));
        Assert.That(await app.FindAsync("external@example.test"), Is.Null);
    }

    [TestCase("/Account/ExternalLogin")]
    [TestCase("/Account/ExternalLogin?RemoteError=denied")]
    public async Task ExternalLogin_ThatFailed_IsExplained(string url)
    {
        using var app = new SampleApp(externalLogin: true);
        var browser = app.Open();
        await browser.GoAsync(url);
        Assert.That(browser.Alert, Is.EqualTo("The external login did not work. Please try again."));
    }

    // ---- Addresses and compatibility

    [Test]
    public async Task AnAppsOtherPages_WorkAmongThem()
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = await app.LogInAsync();
        await browser.GoAsync("/Account/Manage/AccessTokens");
        Assert.That(browser.Page.QuerySelector("h1")!.TextContent, Is.EqualTo("Access tokens"));
    }

    [TestCase("/Account/Nothing")]
    [TestCase("/Account")]
    [TestCase("/Account/Logout")]
    public async Task UnknownAddresses_AreNotFound(string url)
    {
        using var app = new SampleApp();
        var browser = app.Open();
        await browser.GoAsync(url);
        Assert.That(browser.Status, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task Addresses_IgnoreCase()
    {
        using var app = new SampleApp();
        var browser = app.Open();
        await browser.GoAsync("/account/login");
        Assert.That(browser.Form("login"), Is.Not.Null);
    }

    /// <summary>
    /// These names are those of the ASP.NET Core template that the apps' own copies came from. In a blue/green deploy a
    /// form opened on the old copy is submitted to the new one, and links in e-mails outlive every deploy.
    /// </summary>
    [TestCase("/Account/Login", "login", "Input.Email Input.Password Input.RememberMe")]
    [TestCase("/Account/Register", "register", "Input.Email Input.Password Input.ConfirmPassword")]
    [TestCase("/Account/ForgotPassword", "forgot-password", "Input.Email")]
    [TestCase("/Account/ResetPassword?code=YWJj", "reset-password", "Input.Code Input.Email Input.Password Input.ConfirmPassword")]
    [TestCase("/Account/ResendEmailConfirmation", "resend-email-confirmation", "Input.Email")]
    [TestCase("/Account/Manage", "profile", "Input.PhoneNumber")]
    [TestCase("/Account/Manage/Email", "change-email", "Input.NewEmail")]
    [TestCase("/Account/Manage/ChangePassword", "change-password", "Input.OldPassword Input.NewPassword Input.ConfirmPassword")]
    [TestCase("/Account/Manage/EnableAuthenticator", "send-code", "Input.Code")]
    [TestCase("/Account/Manage/ResetAuthenticator", "reset-authenticator", "")]
    [TestCase("/Account/Manage/Passkeys", "add-passkey", "")]
    [TestCase("/Account/Manage/DeletePersonalData", "delete-user", "Input.Password")]
    public async Task FormAndFieldNames_StayTheSame(string url, string form, string fields)
    {
        using var app = new SampleApp();
        await app.AddUserAsync();
        var browser = await app.LogInAsync();
        await browser.GoAsync(url);

        var names = browser.Form(form).QuerySelectorAll("input").Select(input => input.GetAttribute("name")).ToArray();
        Assert.That(names, Is.SupersetOf(fields.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
    }

    [TestCase("/Account/Manage")]
    [TestCase("/Account/Manage/PersonalData")]
    public async Task Settings_AreOnlyForSignedInUsers(string url)
    {
        using var app = new SampleApp();
        var browser = app.Open();
        await browser.GoAsync(url);
        Assert.That(browser.Path, Is.EqualTo("/Account/Login"), "Without [Authorize] in the app: the package's base class has it.");
    }

    [Test]
    public void AStatusFromAnAppsOldCopy_IsReadCorrectly() => Assert.Multiple(() =>
    {
        Assert.That(AccountRedirects.StatusCookieName, Is.EqualTo("Identity.StatusMessage"));
        Assert.That(AccountRedirects.ErrorPrefix, Is.EqualTo("Error: "));
    });
}

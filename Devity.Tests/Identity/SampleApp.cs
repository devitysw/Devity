using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Encodings.Web;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using Devity.Identity;
using Devity.IdentityTest;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Devity.Tests.Identity;

/// <summary>Devity.IdentityTest on its own in-memory database, with a mailbox instead of a mail server.</summary>
public sealed class SampleApp : WebApplicationFactory<Program>
{
    public const string Password = "correct1horse";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly Action<DevityIdentityOptions>? _configure;
    private readonly string _environment;
    private readonly bool _externalLogin;

    public Mailbox? Mail { get; }

    public SampleApp(Action<DevityIdentityOptions>? configure = null, bool mail = true, bool externalLogin = false, string environment = "Development")
    {
        _connection.Open();
        _configure = configure;
        _environment = environment;
        _externalLogin = externalLogin;
        Mail = mail ? new Mailbox() : null;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(_environment);
        builder.ConfigureLogging(logging => logging.ClearProviders());

        // Production needs these before the mail service is replaced below.
        foreach (var (name, value) in new[]
        {
            ("Server", "mail.test"), ("Port", "587"), ("Security", "true"), ("Account", "a"), ("Password", "p"),
            ("SenderName", "n"), ("SenderEmail", "app@mail.test"),
        })
            builder.UseSetting($"Email:{name}", value);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<DbContextOptions<SampleContext>>();
            services.AddDbContext<SampleContext>(o => o.UseSqlite(_connection));

            services.RemoveAll<IAccountMail<SampleUser>>();
            if (Mail is not null)
                services.AddSingleton<IAccountMail<SampleUser>>(Mail);

            _configure?.Invoke((DevityIdentityOptions)services.Single(s => s.ServiceType == typeof(DevityIdentityOptions)).ImplementationInstance!);

            if (_externalLogin)
                services.AddAuthentication().AddScheme<FakeLoginOptions, FakeLogin>("Fake", "Fake provider", _ => { });
        });
    }

    public Browser Open() => new(CreateDefaultClient(new Uri("https://localhost")));

    public async Task<T> WithUsersAsync<T>(Func<UserManager<SampleUser>, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<UserManager<SampleUser>>());
    }

    public Task<SampleUser?> FindAsync(string email) => WithUsersAsync(users => users.FindByEmailAsync(email));

    public Task<SampleUser> AddUserAsync(string email = "user@example.test", bool confirmed = true, string? password = Password) =>
        WithUsersAsync(async users =>
        {
            var user = new SampleUser { UserName = email, Email = email, EmailConfirmed = confirmed, FullName = "Test User" };
            var result = password is null ? await users.CreateAsync(user) : await users.CreateAsync(user, password);
            Assert.That(result.Succeeded, Is.True, string.Join(" ", result.Errors.Select(e => e.Description)));
            return user;
        });

    /// <summary>A browser with a user signed in through the login page.</summary>
    public async Task<Browser> LogInAsync(string email = "user@example.test", string password = Password)
    {
        var browser = Open();
        await browser.GoAsync("/Account/Login");
        await browser.SubmitAsync("login", new() { ["Input.Email"] = email, ["Input.Password"] = password });
        Assert.That(browser.Path, Is.EqualTo("/"), browser.Text);
        return browser;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _connection.Dispose();
    }
}

public sealed record Sent(string Kind, string To, string Link);

public sealed class Mailbox : IAccountMail<SampleUser>
{
    public List<Sent> Messages { get; } = [];
    public bool Broken { get; set; }

    private Task Add(string kind, string to, string link)
    {
        if (Broken)
            throw new InvalidOperationException("The mail server is down.");
        Messages.Add(new(kind, to, link));
        return Task.CompletedTask;
    }

    public Task SendConfirmationAsync(SampleUser user, string email, string link) => Add("confirmation", email, link);
    public Task SendEmailChangeAsync(SampleUser user, string newEmail, string link) => Add("change", newEmail, link);
    public Task SendPasswordResetAsync(SampleUser user, string email, string link) => Add("reset", email, link);
}

/// <summary>An external provider that signs everybody in at once as the same person.</summary>
public sealed class FakeLoginOptions : AuthenticationSchemeOptions;

public sealed class FakeLogin(IOptionsMonitor<FakeLoginOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<FakeLoginOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync() => Task.FromResult(AuthenticateResult.NoResult());

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var identity = new ClaimsIdentity(
            [new(ClaimTypes.NameIdentifier, "fake-id"), new(ClaimTypes.Email, "external@example.test")], "Fake");
        await Context.SignInAsync(IdentityConstants.ExternalScheme, new ClaimsPrincipal(identity), properties);
        Response.Redirect(properties.RedirectUri!);
    }
}

/// <summary>Opens pages and submits their forms like a browser without scripts: cookies, redirects, hidden fields.</summary>
public sealed class Browser(HttpClient client)
{
    private readonly CookieContainer _cookies = new();

    public Uri Url { get; private set; } = new("https://localhost/");
    public HttpStatusCode Status { get; private set; }
    public IHtmlDocument Page { get; private set; } = default!;
    public byte[] Body { get; private set; } = [];
    public HttpContentHeaders Headers { get; private set; } = default!;

    /// <summary>Every address a redirect named, in order.</summary>
    public List<string> Redirects { get; } = [];

    public string Path => Url.AbsolutePath;
    public string Text => $"{Status} {Url}\n{Page.Body?.TextContent}";
    public string? Alert => Page.QuerySelector("[role=alert]")?.TextContent.Trim();
    public string[] Errors => [.. Page.QuerySelectorAll(".validation-message").Select(e => e.TextContent)];
    public CookieCollection Cookies => _cookies.GetCookies(Url);

    public Task GoAsync(string url) => SendAsync(HttpMethod.Get, new Uri(Url, url), null);

    public IHtmlFormElement Form(string name) =>
        Page.QuerySelectorAll("form").OfType<IHtmlFormElement>().SingleOrDefault(form => form.QuerySelector("input[name=_handler]")?.GetAttribute("value") == name)
        ?? throw new AssertionException($"There is no form '{name}' on this page:\n{Text}");

    /// <summary>Submits the form with this name, with what is in its fields and <paramref name="values"/> on top.</summary>
    public Task SubmitAsync(string name, Dictionary<string, string>? values = null) => SubmitAsync(Form(name), values);

    public Task SubmitAsync(IHtmlFormElement form, Dictionary<string, string>? values = null)
    {
        var fields = new Dictionary<string, string>();
        foreach (var input in form.QuerySelectorAll("input").OfType<IHtmlInputElement>())
            if (input.Name is { Length: > 0 } name && !input.IsDisabled && (input.Type != "checkbox" || input.IsChecked))
                fields[name] = input.Value;
        foreach (var (name, value) in values ?? [])
            fields[name] = value;

        var action = form.GetAttribute("action");
        return PostAsync(string.IsNullOrEmpty(action) ? Url.PathAndQuery : "/" + action.TrimStart('/'), fields);
    }

    public Task PostAsync(string url, Dictionary<string, string> fields) =>
        SendAsync(HttpMethod.Post, new Uri(Url, url), fields);

    private async Task SendAsync(HttpMethod method, Uri url, Dictionary<string, string>? fields)
    {
        for (var hops = 0; ; hops++)
        {
            Assert.That(hops, Is.LessThan(10), "Too many redirects.");

            using var request = new HttpRequestMessage(method, url);
            if (_cookies.GetCookieHeader(url) is { Length: > 0 } cookies)
                request.Headers.Add("Cookie", cookies);
            if (fields is not null)
                request.Content = new FormUrlEncodedContent(fields);

            using var response = await client.SendAsync(request);
            Url = url;
            if (response.Headers.TryGetValues("Set-Cookie", out var set))
                foreach (var cookie in set)
                    _cookies.SetCookies(url, cookie);

            if (response.Headers.Location is { } location)
            {
                Redirects.Add(location.OriginalString);
                url = new Uri(url, location);
                Assert.That(url.Host, Is.EqualTo("localhost"), "Redirected to another site.");
                (method, fields) = (HttpMethod.Get, null);
                continue;
            }

            Status = response.StatusCode;
            Headers = response.Content.Headers;
            Body = await response.Content.ReadAsByteArrayAsync();
            Page = await new HtmlParser().ParseDocumentAsync(await response.Content.ReadAsStringAsync());
            return;
        }
    }
}

public static class Totp
{
    /// <summary>The code an authenticator app shows now for this key.</summary>
    public static string Code(string key)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = string.Concat(key.Replace(" ", "").ToUpperInvariant().Select(c => Convert.ToString(alphabet.IndexOf(c), 2).PadLeft(5, '0')));
        var secret = Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2)).ToArray();

        var step = BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30);
        if (BitConverter.IsLittleEndian)
            Array.Reverse(step);

        var hash = HMACSHA1.HashData(secret, step);
        var offset = hash[^1] & 0xf;
        var number = ((hash[offset] & 0x7f) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (number % 1_000_000).ToString("D6");
    }
}

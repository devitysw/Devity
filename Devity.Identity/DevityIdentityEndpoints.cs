using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Devity.Identity;

public static class DevityIdentityEndpoints
{
    /// <summary>Not read by the package. Still sent, because the template's page, which may run beside it during a deployment, asks for it.</summary>
    private const string LoginCallback = "LoginCallback";

    internal const string LinkLoginCallback = "LinkLoginCallback";

    /// <summary>
    /// Maps what the account pages post to: logout, external logins, passkey prompts and the personal data download.
    /// Call it once, next to <c>MapRazorComponents</c>.
    /// </summary>
    public static IEndpointConventionBuilder MapDevityIdentity<TUser>(this IEndpointRouteBuilder endpoints)
        where TUser : class
    {
        var options = endpoints.ServiceProvider.GetRequiredService<DevityIdentityOptions>();
        RequireMail<TUser>(endpoints.ServiceProvider, options);
        CheckMissingFeatures<TUser>(endpoints.ServiceProvider, options);

        var account = endpoints.MapGroup("/Account");

        account.MapPost("/PerformExternalLogin", (
            HttpContext context, [FromServices] SignInManager<TUser> signIn, [FromForm] string provider, [FromForm] string? returnUrl) =>
        {
            var callback = UriHelper.BuildRelative(context.Request.PathBase, "/Account/ExternalLogin", QueryString.Create(new Dictionary<string, string?>
            {
                ["ReturnUrl"] = returnUrl,
                ["Action"] = LoginCallback,
            }));
            return TypedResults.Challenge(signIn.ConfigureExternalAuthenticationProperties(provider, callback), [provider]);
        });

        account.MapPost("/Logout", async ([FromServices] SignInManager<TUser> signIn, [FromForm] string? returnUrl) =>
        {
            await signIn.SignOutAsync();
            return TypedResults.LocalRedirect(LocalUrl(returnUrl));
        });

        var manage = account.MapGroup("/Manage").RequireAuthorization();

        manage.MapPost("/LinkExternalLogin", async (
            HttpContext context, [FromServices] SignInManager<TUser> signIn, [FromForm] string provider) =>
        {
            await context.SignOutAsync(IdentityConstants.ExternalScheme);

            var callback = UriHelper.BuildRelative(context.Request.PathBase, "/Account/Manage/ExternalLogins",
                QueryString.Create("Action", LinkLoginCallback));
            return TypedResults.Challenge(
                signIn.ConfigureExternalAuthenticationProperties(provider, callback, signIn.UserManager.GetUserId(context.User)), [provider]);
        });

        manage.MapPost("/DownloadPersonalData", DownloadPersonalDataAsync<TUser>);

        if (options.UsePasskeys)
            MapPasskeys<TUser>(account);

        return account;
    }

    private static void MapPasskeys<TUser>(RouteGroupBuilder account)
        where TUser : class
    {
        account.MapPost("/PasskeyCreationOptions", async Task<IResult> (
            HttpContext context, [FromServices] SignInManager<TUser> signIn, [FromServices] IAntiforgery antiforgery) =>
        {
            await antiforgery.ValidateRequestAsync(context);

            var users = signIn.UserManager;
            if (await users.GetUserAsync(context.User) is not { } user)
                return TypedResults.NotFound();

            var name = await users.GetUserNameAsync(user) ?? "User";
            return Json(await signIn.MakePasskeyCreationOptionsAsync(new()
            {
                Id = await users.GetUserIdAsync(user), Name = name, DisplayName = name,
            }));
        });

        account.MapPost("/PasskeyRequestOptions", async (
            HttpContext context, [FromServices] SignInManager<TUser> signIn, [FromServices] IAntiforgery antiforgery, [FromQuery] string? username) =>
        {
            await antiforgery.ValidateRequestAsync(context);

            var user = string.IsNullOrEmpty(username) ? null : await signIn.UserManager.FindByNameAsync(username);
            return Json(await signIn.MakePasskeyRequestOptionsAsync(user));
        });

        static IResult Json(string json) => TypedResults.Content(json, contentType: "application/json");
    }

    private static async Task<IResult> DownloadPersonalDataAsync<TUser>(
        HttpContext context, [FromServices] UserManager<TUser> users, [FromServices] ILoggerFactory loggers)
        where TUser : class
    {
        if (await users.GetUserAsync(context.User) is not { } user)
            return TypedResults.NotFound();

        loggers.CreateLogger("Devity.Identity").LogInformation("User {UserId} downloaded their personal data.", await users.GetUserIdAsync(user));

        var data = typeof(TUser).GetProperties()
            .Where(property => Attribute.IsDefined(property, typeof(PersonalDataAttribute)))
            .ToDictionary(property => property.Name, property => property.GetValue(user)?.ToString() ?? "null");

        foreach (var login in await users.GetLoginsAsync(user))
            data[$"{login.LoginProvider} external login provider key"] = login.ProviderKey;

        data["Authenticator Key"] = await users.GetAuthenticatorKeyAsync(user) ?? "null";

        return TypedResults.File(JsonSerializer.SerializeToUtf8Bytes(data), "application/json", "PersonalData.json");
    }

    /// <summary>An address in this app, for <c>LocalRedirect</c>, which throws for any other.</summary>
    internal static string LocalUrl(string? url)
    {
        var path = (url ?? "").TrimStart('~', '/');
        return path.Contains('\\') || !Uri.IsWellFormedUriString(path, UriKind.Relative) ? "~/" : $"~/{path}";
    }

    /// <summary>Nobody could confirm an account without mail, so nobody new could ever log in.</summary>
    private static void RequireMail<TUser>(IServiceProvider services, DevityIdentityOptions options)
        where TUser : class
    {
        var signIn = options.Identity.SignIn;
        if (!signIn.RequireConfirmedAccount && !signIn.RequireConfirmedEmail
            || services.GetRequiredService<IHostEnvironment>().IsDevelopment())
            return;

        using var scope = services.CreateScope();
        if (!scope.ServiceProvider.GetRequiredService<AccountMailer<TUser>>().Available)
            throw new InvalidOperationException(
                "New accounts must be confirmed (Identity.SignIn), but the app can't send e-mail. Call AddDevityAccountMail, "
                + "register an IAccountMail or IEmailSender, or turn the confirmation off.");
    }

    /// <summary>A feature the app says it doesn't have must be off: its pages may not exist.</summary>
    private static void CheckMissingFeatures<TUser>(IServiceProvider services, DevityIdentityOptions options)
        where TUser : class
    {
        var app = Assembly.Load(new AssemblyName(services.GetRequiredService<IHostEnvironment>().ApplicationName));
        using var scope = services.CreateScope();

        foreach (var without in app.GetCustomAttributes<WithoutAccountFeatureAttribute>())
        {
            var fix = without.Feature switch
            {
                AccountFeature.Passkeys when options.UsePasskeys => "set o.Passkeys = false",
                AccountFeature.Registration when options.RegistrationOpen => "set o.RegistrationOpen = false",
                AccountFeature.Email when scope.ServiceProvider.GetRequiredService<AccountMailer<TUser>>().Available => "don't register a mail service for it",
                AccountFeature.ExternalLogins when scope.ServiceProvider.GetRequiredService<SignInManager<TUser>>()
                    .GetExternalAuthenticationSchemesAsync().GetAwaiter().GetResult().Any() => "remove the external logins",
                _ => null,
            };

            if (fix is not null)
                throw new InvalidOperationException(
                    $"The app has [assembly: WithoutAccountFeature(AccountFeature.{without.Feature})], but the feature is on: {fix}, "
                    + "or remove the attribute and add the pages that the build then asks for.");
        }
    }
}

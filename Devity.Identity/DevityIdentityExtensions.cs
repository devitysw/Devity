using Devity.Mailing;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Devity.Identity;

public static class DevityIdentityExtensions
{
    /// <summary>
    /// Sets up ASP.NET Core Identity for Blazor with cookies, and the services of the account pages. Add the stores to
    /// what it returns: <c>.AddEntityFrameworkStores&lt;ApplicationDbContext&gt;()</c>, and roles if the app has them.
    /// <para>
    /// In the app, two pages render the account pages (see README.md), and <c>app.MapDevityIdentity&lt;TUser&gt;()</c>
    /// maps the addresses their forms post to. External logins are added as usual, with <c>AddAuthentication()</c>.
    /// </para>
    /// </summary>
    public static IdentityBuilder AddDevityIdentity<TUser>(this IServiceCollection services, Action<DevityIdentityOptions> configure)
        where TUser : class
    {
        var options = new DevityIdentityOptions();
        configure(options);

        if (string.IsNullOrWhiteSpace(options.AppName))
            throw new InvalidOperationException("AddDevityIdentity needs AppName: authenticator apps and e-mails show it.");

        services.AddSingleton(options);
        services.AddSingleton<AccountTexts>();
        services.AddScoped<AccountRedirects>();
        services.AddScoped<AccountLinks>();
        services.AddScoped<AccountMailer<TUser>>();
        services.TryAddScoped<AccountEvents<TUser>>();

        services.AddCascadingAuthenticationState();
        services.AddScoped<AuthenticationStateProvider, RevalidatingAccountState<TUser>>();

        // All of Identity's cookies. Without the two for two-factor authentication, logging in with it fails.
        services.AddAuthentication(authentication =>
            {
                authentication.DefaultScheme = IdentityConstants.ApplicationScheme;
                authentication.DefaultSignInScheme = IdentityConstants.ExternalScheme;
            })
            .AddIdentityCookies();

        return services.AddIdentityCore<TUser>(identity =>
            {
                identity.ClaimsIdentity = options.Identity.ClaimsIdentity;
                identity.Lockout = options.Identity.Lockout;
                identity.Password = options.Identity.Password;
                identity.SignIn = options.Identity.SignIn;
                identity.Stores = options.Identity.Stores;
                identity.Tokens = options.Identity.Tokens;
                identity.User = options.Identity.User;
            })
            .AddSignInManager()
            .AddDefaultTokenProviders()
            .AddErrorDescriber<AccountErrorDescriber>();
    }

    /// <summary>
    /// Sends the account e-mails with the package's own templates through the mail server of the <c>Email</c> settings
    /// (<see cref="Devity.Mailing.ServiceCollectionExtensions"/>: Mailpit in Development, required settings elsewhere).
    /// An app with its own templates registers an <see cref="IAccountMail{TUser}"/> or
    /// <see cref="IEmailSender{TUser}"/> instead.
    /// </summary>
    public static IdentityBuilder AddDevityAccountMail<TUser>(this IdentityBuilder builder, ConfigurationManager configuration)
        where TUser : class
    {
        builder.Services.AddDevityMailing<DevityAccountMail<TUser>>(configuration);
        builder.Services.AddScoped<IAccountMail<TUser>>(services => services.GetRequiredService<DevityAccountMail<TUser>>());
        return builder;
    }
}

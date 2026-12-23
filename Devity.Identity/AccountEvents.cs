using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace Devity.Identity;

/// <summary>A new account, before or after it is saved.</summary>
/// <param name="User">The user. Set the app's own properties in <see cref="AccountEvents{TUser}.CreatingAsync"/>.</param>
/// <param name="Input">What was filled in; the app's own type when it uses <see cref="DevityIdentityOptions.RegisterWith{TInput, TFields}"/>.</param>
/// <param name="HttpContext">The request.</param>
/// <param name="ExternalLogin">The external login the account is made with, or null for one with a password.</param>
public sealed record NewAccount<TUser>(TUser User, RegisterInput Input, HttpContext HttpContext, ExternalLoginInfo? ExternalLogin);

/// <summary>
/// What the app wants to do when an account is made. Inherit it and register it with
/// <c>AddScoped&lt;AccountEvents&lt;TUser&gt;, MyAccountEvents&gt;()</c>.
/// </summary>
public class AccountEvents<TUser>
    where TUser : class
{
    /// <summary>Returns the reason why this person can't have an account, or null when they can.</summary>
    public virtual Task<string?> RefuseAsync(NewAccount<TUser> account) => Task.FromResult<string?>(null);

    /// <summary>Runs before the user is saved: copy the app's own fields to it here.</summary>
    public virtual Task CreatingAsync(NewAccount<TUser> account) => Task.CompletedTask;

    /// <summary>Runs after the user is saved, before the confirmation e-mail is sent.</summary>
    public virtual Task CreatedAsync(NewAccount<TUser> account) => Task.CompletedTask;
}

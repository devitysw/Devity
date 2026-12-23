using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace Devity.Identity.Pages;

/// <summary>
/// What every account page has. An app replaces a page by giving its own component the same route; it can inherit the
/// package's page (<c>@inherits LoginPage&lt;TUser&gt;</c>) to keep the behaviour and write only the markup.
/// </summary>
public abstract class AccountPageBase<TUser> : ComponentBase
    where TUser : class
{
    [Inject] protected UserManager<TUser> Users { get; set; } = default!;
    [Inject] protected SignInManager<TUser> SignIn { get; set; } = default!;
    [Inject] protected DevityIdentityOptions Options { get; set; } = default!;
    [Inject] protected AccountTexts Texts { get; set; } = default!;
    [Inject] protected AccountRedirects Redirects { get; set; } = default!;
    [Inject] protected AccountLinks Links { get; set; } = default!;
    [Inject] protected AccountMailer<TUser> Mail { get; set; } = default!;
    [Inject] protected NavigationManager Navigation { get; set; } = default!;

    [CascadingParameter] protected HttpContext HttpContext { get; set; } = default!;

    /// <summary>What went wrong, shown above the form.</summary>
    protected string? Error { get; set; }

    /// <summary>What went well, shown above the form.</summary>
    protected string? Message { get; set; }

    protected bool IsGet => HttpMethods.IsGet(HttpContext.Request.Method);

    /// <summary>The text in the language of the account pages.</summary>
    protected string T(string text) => Texts[text];

    protected string T(string text, params object[] arguments) => Texts.Format(text, arguments);

    /// <summary>The browser tab's title.</summary>
    protected string Tab(string title) => string.Format(Options.TitleFormat, title);

    protected string Describe(IdentityResult result) => string.Join(" ", result.Errors.Select(error => error.Description));

    /// <summary>The address of an account page that comes back to <paramref name="returnUrl"/> afterwards.</summary>
    protected string WithReturnUrl(string path, string? returnUrl) =>
        string.IsNullOrEmpty(returnUrl) ? path : $"{path}?ReturnUrl={Uri.EscapeDataString(returnUrl)}";

    protected string PasswordHint => T("At least {0} characters", Users.Options.Password.RequiredLength);

    /// <summary>Sends the e-mail that confirms the address of a new account. False when it could not be sent.</summary>
    protected async Task<bool> SendConfirmationAsync(TUser user, string email, string? returnUrl = null) =>
        await Mail.SendConfirmationAsync(user, email, await ConfirmationLinkAsync(user, returnUrl));

    protected async Task<string> ConfirmationLinkAsync(TUser user, string? returnUrl = null) =>
        Links.Build("Account/ConfirmEmail", new()
        {
            ["userId"] = await Users.GetUserIdAsync(user),
            ["code"] = AccountLinks.Encode(await Users.GenerateEmailConfirmationTokenAsync(user)),
            ["returnUrl"] = returnUrl,
        });
}

/// <summary>A page under <c>/Account/Manage</c>: it has the signed-in user.</summary>
public abstract class ManagePageBase<TUser> : AccountPageBase<TUser>
    where TUser : class
{
    /// <summary>The signed-in user; null only when the page is redirecting away because there is none.</summary>
    protected TUser? CurrentUser { get; private set; }

    protected sealed override async Task OnInitializedAsync()
    {
        CreateInput();

        CurrentUser = await Users.GetUserAsync(HttpContext.User);
        if (CurrentUser is null)
        {
            Redirects.ToWithStatus("Account/InvalidUser", T("Your account could not be loaded. Please log in again."), HttpContext, isError: true);
            return;
        }

        await LoadAsync(CurrentUser);
    }

    /// <summary>Makes the form's model when the form was not submitted.</summary>
    protected virtual void CreateInput() { }

    /// <summary>Loads what the page shows.</summary>
    protected virtual Task LoadAsync(TUser user) => Task.CompletedTask;
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;

namespace Devity.Identity.Pages;

/// <summary>
/// What every account page has. The package has the behaviour of the pages and no markup: each app writes its own page and
/// inherits it, such as <c>@inherits LoginPage&lt;ApplicationUser&gt;</c>. What the markup must use is marked with
/// <see cref="AccountPartAttribute"/>.
/// </summary>
public abstract class AccountPageBase : ComponentBase
{
    private bool _statusRead;
    private AccountStatus? _leftStatus;

    [Inject] protected DevityIdentityOptions Options { get; set; } = default!;
    [Inject] protected AccountTexts Texts { get; set; } = default!;
    [Inject] protected AccountRedirects Redirects { get; set; } = default!;
    [Inject] protected NavigationManager Navigation { get; set; } = default!;

    [CascadingParameter] protected HttpContext HttpContext { get; set; } = default!;

    /// <summary>What went wrong; shown as <see cref="Status"/>.</summary>
    protected string? Error { get; set; }

    /// <summary>What went well; shown as <see cref="Status"/>.</summary>
    protected string? Message { get; set; }

    /// <summary>The result of what was just done on this page, else what the page before left; null when there is nothing to say.</summary>
    [AccountPart]
    protected AccountStatus? Status =>
        !string.IsNullOrEmpty(Error) ? new(Error, IsError: true)
        : !string.IsNullOrEmpty(Message) ? new(Message, IsError: false)
        : LeftStatus();

    protected bool IsGet => HttpMethods.IsGet(HttpContext.Request.Method);

    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (!parameters.TryGetValue<HttpContext>(nameof(HttpContext), out _))
            throw new InvalidOperationException("The account pages need the request: put @attribute [ExcludeFromInteractiveRouting] on them.");

        return base.SetParametersAsync(parameters);
    }

    /// <summary>The text in the language of the account pages.</summary>
    protected string T(string text) => Texts[text];

    protected string T(string text, params object[] arguments) => Texts.Format(text, arguments);

    /// <summary>The address of an account page that comes back to <paramref name="returnUrl"/> afterwards.</summary>
    protected string WithReturnUrl(string path, string? returnUrl) =>
        string.IsNullOrEmpty(returnUrl) ? path : $"{path}?ReturnUrl={Uri.EscapeDataString(returnUrl)}";

    /// <summary>A form that this page handles.</summary>
    protected AccountFormInfo Form(
        string name, Func<Task> submit, object? model = null, Dictionary<string, string?>? hidden = null,
        IReadOnlyCollection<string>? skip = null, Func<bool>? needsValidation = null) => new()
        {
            Name = name,
            Submit = EventCallback.Factory.Create(this, submit),
            Model = model,
            Hidden = hidden ?? [],
            Skip = skip ?? [],
            NeedsValidation = needsValidation,
        };

    private AccountStatus? LeftStatus()
    {
        if (_statusRead)
            return _leftStatus;

        _statusRead = true;
        if (HttpContext.Request.Cookies[AccountRedirects.StatusCookieName] is not { Length: > 0 } left)
            return null;

        if (!HttpContext.Response.HasStarted)
            HttpContext.Response.Cookies.Delete(AccountRedirects.StatusCookieName);

        return _leftStatus = left.StartsWith(AccountRedirects.ErrorPrefix, StringComparison.Ordinal)
            ? new(left[AccountRedirects.ErrorPrefix.Length..], IsError: true)
            : new(left, left.StartsWith("Error", StringComparison.Ordinal));
    }
}

/// <summary>A page that works with accounts.</summary>
public abstract class AccountPageBase<TUser> : AccountPageBase
    where TUser : class
{
    [Inject] protected UserManager<TUser> Users { get; set; } = default!;
    [Inject] protected SignInManager<TUser> SignIn { get; set; } = default!;
    [Inject] protected AccountLinks Links { get; set; } = default!;
    [Inject] protected AccountMailer<TUser> Mail { get; set; } = default!;

    protected string Describe(IdentityResult result) => string.Join(" ", result.Errors.Select(error => error.Description));

    /// <summary>The app's external logins, with forms that start them.</summary>
    protected async Task<IReadOnlyList<ExternalLoginOption>> ExternalLoginsAsync(string? returnUrl) =>
        [.. (await SignIn.GetExternalAuthenticationSchemesAsync()).Select(scheme => new ExternalLoginOption
        {
            Scheme = scheme.Name,
            Name = scheme.DisplayName ?? scheme.Name,
            Form = AccountFormInfo.PostTo("Account/PerformExternalLogin", new() { ["provider"] = scheme.Name, ["ReturnUrl"] = returnUrl }),
        })];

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

/// <summary>A page under <c>/Account/Manage</c>: only for signed-in users.</summary>
[Authorize]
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

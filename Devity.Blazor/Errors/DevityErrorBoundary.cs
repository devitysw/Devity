using System.Security.Cryptography;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Nexlo.Client;

namespace Devity.Blazor;

/// <summary>
/// The error boundary for a layout's <c>@Body</c>: a component's exception shows <see cref="ErrorTemplate"/> in place
/// of the page instead of ending the circuit; navigating elsewhere recovers on its own. The exception is logged at
/// Error (Nexlo reports it) with the id shown to the user, except exceptions that only mean the browser went away.
/// No visual design ships: the app's template decides the look.
/// <code>
/// &lt;DevityErrorBoundary&gt;
///     &lt;ChildContent&gt;@Body&lt;/ChildContent&gt;
///     &lt;ErrorTemplate Context="error"&gt;
///         &lt;p&gt;@error.Message (@error.ErrorId)&lt;/p&gt;
///         &lt;button @onclick="error.Recover"&gt;@error.TryAgainText&lt;/button&gt;
///     &lt;/ErrorTemplate&gt;
/// &lt;/DevityErrorBoundary&gt;
/// </code>
/// </summary>
public sealed class DevityErrorBoundary : ErrorBoundaryBase, IDisposable
{
    [Inject] private IServiceProvider Services { get; set; } = default!;

    [Inject] private NavigationManager Navigation { get; set; } = default!;

    [Inject] private ILoggerFactory LoggerFactory { get; set; } = default!;

    /// <summary>The app's markup in place of the failed content.</summary>
    [Parameter] public RenderFragment<DevityError>? ErrorTemplate { get; set; }

    /// <summary>Recover when the user navigates elsewhere. Default true.</summary>
    [Parameter] public bool RecoverOnNavigation { get; set; } = true;

    private string? errorId;
    private bool subscribed;

    protected override void OnInitialized()
    {
        if (RecoverOnNavigation)
        {
            Navigation.LocationChanged += OnLocationChanged;
            subscribed = true;
        }
    }

    protected override Task OnErrorAsync(Exception exception)
    {
        errorId = NewErrorId();
        if (!NexloCircuitErrors.IsCircuitClosed(exception))
        {
            LoggerFactory.CreateLogger<DevityErrorBoundary>()
                .LogError(exception, "A component failed (error {ErrorId}).", errorId);
        }

        return Task.CompletedTask;
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        if (CurrentException is null)
        {
            builder.AddContent(0, ChildContent);
            return;
        }

        var localizer = Services.GetService<IStringLocalizer<DevityLocalization>>();
        string Localize(string key) => localizer?[key].Value ?? key;
        var isDevelopment = Services.GetService<IHostEnvironment>()?.IsDevelopment() == true;
        var error = new DevityError(
            errorId ?? NewErrorId(),
            Recover,
            isDevelopment ? CurrentException : null,
            Localize("Something went wrong here."),
            Localize("Try again"));

        if (ErrorTemplate is not null)
        {
            builder.AddContent(1, ErrorTemplate(error));
        }
        else if (ErrorContent is not null)
        {
            builder.AddContent(2, ErrorContent(CurrentException));
        }
        else
        {
            builder.OpenElement(3, "div");
            builder.AddAttribute(4, "class", "devity-error-boundary");
            builder.AddAttribute(5, "role", "alert");
            builder.OpenElement(6, "p");
            builder.AddContent(7, $"{error.Message} ({error.ErrorId})");
            builder.CloseElement();
            builder.OpenElement(8, "button");
            builder.AddAttribute(9, "type", "button");
            builder.AddAttribute(10, "onclick", EventCallback.Factory.Create(this, Recover));
            builder.AddContent(11, error.TryAgainText);
            builder.CloseElement();
            builder.CloseElement();
        }
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        if (CurrentException is not null)
        {
            _ = InvokeAsync(Recover);
        }
    }

    private static string NewErrorId() => Convert.ToHexString(RandomNumberGenerator.GetBytes(4)).ToLowerInvariant();

    public void Dispose()
    {
        if (subscribed)
        {
            Navigation.LocationChanged -= OnLocationChanged;
        }
    }
}

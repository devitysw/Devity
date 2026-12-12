using System.Diagnostics;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Devity.Blazor;

/// <summary>
/// For the app's own /Error page: the request id, whether details may be shown, and default texts. The page and its
/// design stay in the app.
/// <code>
/// &lt;DevityErrorInfo Context="info"&gt;
///     &lt;h1&gt;@info.Title&lt;/h1&gt;
///     &lt;p&gt;@info.Message&lt;/p&gt;
///     @if (info.RequestId is not null) { &lt;code&gt;@info.RequestId&lt;/code&gt; }
/// &lt;/DevityErrorInfo&gt;
/// </code>
/// </summary>
public sealed class DevityErrorInfo : LocalizedComponentBase
{
    [Inject] private IServiceProvider Services { get; set; } = default!;

    [Parameter, EditorRequired] public RenderFragment<DevityErrorPageInfo> ChildContent { get; set; } = default!;

    protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
    {
        var info = new DevityErrorPageInfo(
            Activity.Current?.Id,
            Services.GetService<IHostEnvironment>()?.IsDevelopment() == true,
            Localize("Error"),
            Localize("An error occurred while processing your request."));
        builder.AddContent(0, ChildContent(info));
    }
}

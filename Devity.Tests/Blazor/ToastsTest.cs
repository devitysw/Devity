using Microsoft.JSInterop;

namespace Devity.Tests.Blazor;

public class ToastsTest
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(2);

    [Test]
    public async Task ShowsToastInDefaultStack()
    {
        using var ctx = NewContext();

        var cut = ctx.RenderComponent<Toasts>();
        await cut.InvokeAsync(() => cut.Instance.RunToast(new Toasts.Toast("Saved.", Toasts.ToastType.Success)));

        // NUnit records a failed Assert even when it's caught, so wait on a plain condition and assert afterwards.
        cut.WaitForState(() => cut.Markup.Contains("data-active=\"True\""), Wait);

        Assert.That(cut.Markup, Does.Contain("Saved."));
        Assert.That(cut.Find("div").ClassName, Does.Contain("dv:fixed"));

        var toast = cut.Find(".devity-toast");
        Assert.That(toast.GetAttribute("data-state"), Is.EqualTo(nameof(Toasts.ToastState.Shown)));
        Assert.That(toast.GetAttribute("style"), Does.Contain("--devity-toast-duration: 500ms"));
    }

    [Test]
    public async Task TemplateGetsBuiltInMotionAndSlidesOutWhenDismissed()
    {
        using var ctx = NewContext();
        Toasts.ToastContext? latest = null;

        var cut = ctx.RenderComponent<Toasts>(parameters => parameters
            .Add(p => p.LeaveDurationMilliseconds, 60_000)
            .Add(p => p.ToastTemplate, context =>
            {
                latest = context;
                return $"<p class=\"toast\">{context.Toast.Text}</p>";
            }));

        await cut.InvokeAsync(() => cut.Instance.RunToast(new Toasts.Toast("Hello", DurationMilliseconds: 60_000)));
        cut.WaitForState(() => latest?.State == Toasts.ToastState.Shown, Wait);

        await cut.InvokeAsync(() => latest!.Dismiss());
        cut.WaitForState(() => latest?.State == Toasts.ToastState.Leaving, Wait);

        var wrapper = cut.Find(".devity-toast");
        Assert.That(wrapper.GetAttribute("data-state"), Is.EqualTo(nameof(Toasts.ToastState.Leaving)));
        Assert.That(wrapper.QuerySelector("p.toast")?.TextContent, Is.EqualTo("Hello"));
    }

    [Test]
    public async Task TemplateRendersBareWhenAnimateTemplateIsOff()
    {
        using var ctx = NewContext();
        Toasts.ToastContext? latest = null;

        var cut = ctx.RenderComponent<Toasts>(parameters => parameters
            .Add(p => p.AnimateTemplate, false)
            .Add(p => p.ToastTemplate, context =>
            {
                latest = context;
                return $"<p class=\"toast\">{context.Toast.Text}</p>";
            }));

        await cut.InvokeAsync(() => cut.Instance.RunToast(new Toasts.Toast("Hello", DurationMilliseconds: 60_000)));
        cut.WaitForState(() => latest?.State == Toasts.ToastState.Shown, Wait);

        Assert.That(cut.FindAll(".devity-toast"), Is.Empty);
        Assert.That(cut.Find("div > p.toast").TextContent, Is.EqualTo("Hello"));
    }

    [Test]
    public void ContainerClassReplacesDefaultStack()
    {
        using var ctx = NewContext();

        var cut = ctx.RenderComponent<Toasts>(parameters => parameters
            .Add(p => p.ContainerClass, "contents"));

        Assert.That(cut.Find("div").ClassName, Is.EqualTo("contents"));
    }

    [Test]
    public async Task TemplateRendersEachToastAndCanDismissIt()
    {
        using var ctx = NewContext();
        Toasts.ToastContext? latest = null;

        var cut = ctx.RenderComponent<Toasts>(parameters => parameters
            .Add(p => p.LeaveDurationMilliseconds, 0)
            .Add(p => p.ToastTemplate, context =>
            {
                latest = context;
                return $"<p class=\"toast\" data-state=\"{context.State}\">{context.Toast.Text}</p>";
            }));

        await cut.InvokeAsync(() => cut.Instance.RunToast(new Toasts.Toast("Hello", DurationMilliseconds: 60_000)));

        cut.WaitForState(() => latest?.State == Toasts.ToastState.Shown, Wait);

        var toast = cut.Find("p.toast");
        Assert.That(toast.TextContent, Is.EqualTo("Hello"));
        Assert.That(toast.GetAttribute("data-state"), Is.EqualTo(nameof(Toasts.ToastState.Shown)));
        Assert.That(cut.Markup, Does.Not.Contain("data-active"));

        await cut.InvokeAsync(() => latest!.Dismiss());

        cut.WaitForState(() => cut.FindAll("p.toast").Count == 0, Wait);
    }

    [Test]
    public async Task MarksToastsAsSwipeableLeftAndRightByDefault()
    {
        using var ctx = new Bunit.TestContext();
        var module = SetupModule(ctx);
        var toast = new Toasts.Toast("Saved.", DurationMilliseconds: 60_000);

        var cut = ctx.RenderComponent<Toasts>();
        await cut.InvokeAsync(() => cut.Instance.RunToast(toast));
        cut.WaitForState(() => cut.Markup.Contains("data-active=\"True\""), Wait);

        Assert.That(cut.Find("div").HasAttribute("data-devity-swipe"), Is.True);
        Assert.That(cut.Find(".devity-toast").GetAttribute("data-devity-toast"), Is.EqualTo(toast.Id.ToString()));

        var enable = module.Invocations.Single(i => i.Identifier == "enableToastSwipe");
        Assert.That(enable.Arguments[2], Is.EqualTo("left right"));
    }

    [Test]
    public async Task TemplateWrapperCarriesTheToastId()
    {
        using var ctx = NewContext();
        var toast = new Toasts.Toast("Hello", DurationMilliseconds: 60_000);

        var cut = ctx.RenderComponent<Toasts>(parameters => parameters
            .Add(p => p.ToastTemplate, context => $"<p class=\"toast\">{context.Toast.Text}</p>"));
        await cut.InvokeAsync(() => cut.Instance.RunToast(toast));
        cut.WaitForState(() => cut.FindAll("p.toast").Count == 1, Wait);

        Assert.That(cut.Find(".devity-toast").GetAttribute("data-devity-toast"), Is.EqualTo(toast.Id.ToString()));
    }

    [Test]
    public void PassesTheChosenDirections()
    {
        using var ctx = new Bunit.TestContext();
        var module = SetupModule(ctx);

        ctx.RenderComponent<Toasts>(parameters => parameters
            .Add(p => p.SwipeToDismiss, Toasts.SwipeDirections.Horizontal | Toasts.SwipeDirections.Up));

        var enable = module.Invocations.Single(i => i.Identifier == "enableToastSwipe");
        Assert.That(enable.Arguments[2], Is.EqualTo("left right up"));
    }

    [Test]
    public void LoadsNoScriptWhenSwipingIsOff()
    {
        using var ctx = new Bunit.TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = ctx.RenderComponent<Toasts>(parameters => parameters
            .Add(p => p.SwipeToDismiss, Toasts.SwipeDirections.None));

        Assert.That(cut.Find("div").HasAttribute("data-devity-swipe"), Is.False);
        Assert.That(ctx.JSInterop.Invocations, Is.Empty);
    }

    [Test]
    public void TurningSwipingOffLaterDisablesIt()
    {
        using var ctx = new Bunit.TestContext();
        var module = SetupModule(ctx);

        var cut = ctx.RenderComponent<Toasts>();
        cut.SetParametersAndRender(parameters => parameters.Add(p => p.SwipeToDismiss, Toasts.SwipeDirections.None));

        Assert.That(module.Invocations.Select(i => i.Identifier), Is.EqualTo(new[] { "enableToastSwipe", "disableToastSwipe" }));
        Assert.That(cut.Find("div").HasAttribute("data-devity-swipe"), Is.False);
    }

    [Test]
    public async Task SwipedToastSlidesOut()
    {
        using var ctx = NewContext();
        var toast = new Toasts.Toast("Saved.", DurationMilliseconds: 60_000);

        var cut = ctx.RenderComponent<Toasts>(parameters => parameters.Add(p => p.LeaveDurationMilliseconds, 60_000));
        await cut.InvokeAsync(() => cut.Instance.RunToast(toast));
        cut.WaitForState(() => cut.Markup.Contains("data-active=\"True\""), Wait);

        await cut.InvokeAsync(() => cut.Instance.DismissSwipedToast(toast.Id.ToString()));
        cut.WaitForState(() => cut.Find(".devity-toast").GetAttribute("data-state") == nameof(Toasts.ToastState.Leaving), Wait);

        // An unknown id (a toast already gone) is ignored.
        await cut.InvokeAsync(() => cut.Instance.DismissSwipedToast(Guid.NewGuid().ToString()));
        Assert.That(cut.FindAll(".devity-toast"), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task DisposingTurnsSwipingOff()
    {
        using var ctx = new Bunit.TestContext();
        var module = SetupModule(ctx);

        var cut = ctx.RenderComponent<Toasts>();
        await cut.Instance.DisposeAsync();

        Assert.That(module.Invocations.Last().Identifier, Is.EqualTo("disableToastSwipe"));
    }

    private const string Module = "./_content/Devity.Blazor/devity-toast-swipe.js";

    private static Bunit.TestContext NewContext()
    {
        var ctx = new Bunit.TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        return ctx;
    }

    private static BunitJSModuleInterop SetupModule(Bunit.TestContext ctx)
    {
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        return ctx.JSInterop.SetupModule(Module);
    }
}

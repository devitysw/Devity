using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.JSInterop;

namespace Devity.Tests.Blazor;

public class DialogBaseTest
{
    private const string FocusElement = "Blazor._internal.domWrapper.focus";

    [Test]
    public async Task OpenAsyncCallsOnOpenShowsTheDialogAndFocusesFocusElement()
    {
        using var ctx = new Bunit.TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.RenderComponent<TestDialog>();

        await cut.InvokeAsync(cut.Instance.OpenAsync);

        Assert.That(cut.Instance.Opened, Is.EqualTo(1));
        Assert.That(cut.Instance.ShownWhenOpened, Is.False);
        Assert.That(cut.FindComponent<DevityDialog>().Instance.IsShown, Is.True);
        var focus = ctx.JSInterop.Invocations.Single(i => i.Identifier == FocusElement);
        Assert.That(focus.Arguments[0], Is.TypeOf<ElementReference>());
    }

    [Test]
    public async Task OpenAsyncRendersWhatOnOpenSetBeforeTheDialogShows()
    {
        using var ctx = new Bunit.TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.RenderComponent<TestDialog>();
        string? titleWhenShown = null;
        cut.Instance.WhenShown = () => titleWhenShown = cut.Find(".devity-dialog-title").TextContent;

        await cut.InvokeAsync(cut.Instance.OpenAsync);

        Assert.That(titleWhenShown, Is.EqualTo("Edit 1"));
    }

    [Test]
    public async Task OpenAsyncWithoutADialogDoesNothing()
    {
        using var ctx = new Bunit.TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.RenderComponent<TestDialog>(parameters => parameters.Add(p => p.RenderDialog, false));

        await cut.InvokeAsync(cut.Instance.OpenAsync);

        Assert.That(cut.Instance.Opened, Is.Zero);
        Assert.That(ctx.JSInterop.Invocations, Is.Empty);
    }

    [Test]
    public async Task OpenReportsAnExceptionFromOpening()
    {
        using var ctx = new Bunit.TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.RenderComponent<TestDialog>(parameters => parameters.Add(p => p.ThrowOnOpen, true));

        await cut.InvokeAsync(cut.Instance.Open);

        var reported = await ctx.Renderer.UnhandledException.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(reported, Is.TypeOf<InvalidOperationException>().With.Message.EqualTo("OnOpen failed"));
        Assert.That(cut.FindComponent<DevityDialog>().Instance.IsShown, Is.False);
    }

    [Test]
    public async Task OpenReportsNothingWhenThePageIsGone()
    {
        using var ctx = new Bunit.TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.JSInterop.SetupVoid(FocusElement, _ => true).SetException(new JSDisconnectedException("The circuit is gone."));
        var cut = ctx.RenderComponent<TestDialog>();

        await cut.InvokeAsync(cut.Instance.Open);
        await Eventually(() => ctx.JSInterop.Invocations.Any(i => i.Identifier == FocusElement));

        Assert.That(ctx.Renderer.UnhandledException.IsCompleted, Is.False);
        Assert.That(cut.FindComponent<DevityDialog>().Instance.IsShown, Is.True);
    }

    [Test]
    public async Task OpenOpensLikeOpenAsync()
    {
        using var ctx = new Bunit.TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var cut = ctx.RenderComponent<TestDialog>();

        await cut.InvokeAsync(cut.Instance.Open);

        await Eventually(() => cut.FindComponent<DevityDialog>().Instance.IsShown && cut.Instance.Opened == 1
            && ctx.JSInterop.Invocations.Any(i => i.Identifier == FocusElement));
        Assert.That(cut.Instance.Opened, Is.EqualTo(1));
        Assert.That(ctx.Renderer.UnhandledException.IsCompleted, Is.False);
    }

    // Open() doesn't wait for the dialog, so a test waits for what it does.
    private static async Task Eventually(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            Assert.That(DateTime.UtcNow, Is.LessThan(deadline), "Timed out waiting.");
            await Task.Delay(10);
        }
    }

    public sealed class TestDialog : DialogBase
    {
        [Parameter]
        public bool ThrowOnOpen { get; set; }

        [Parameter]
        public bool RenderDialog { get; set; } = true;

        public int Opened { get; private set; }

        public bool? ShownWhenOpened { get; private set; }

        public Action? WhenShown { get; set; }

        protected override void OnOpen()
        {
            if (ThrowOnOpen)
                throw new InvalidOperationException("OnOpen failed");

            Opened++;
            ShownWhenOpened = Dialog?.IsShown;
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (!RenderDialog)
                return;

            builder.OpenComponent<DevityDialog>(0);
            builder.AddAttribute(1, nameof(DevityDialog.Title), $"Edit {Opened}");
            builder.AddAttribute(2, nameof(DevityDialog.OnShown), EventCallback.Factory.Create(this, () => WhenShown?.Invoke()));
            builder.AddAttribute(3, nameof(DevityDialog.ChildContent), (RenderFragment)(content =>
            {
                content.OpenElement(0, "input");
                content.AddAttribute(1, "id", "field");
                content.AddElementReferenceCapture(2, element => FocusElement = element);
                content.CloseElement();
            }));
            builder.AddComponentReferenceCapture(4, component => Dialog = (DevityDialog)component);
            builder.CloseComponent();
        }
    }
}

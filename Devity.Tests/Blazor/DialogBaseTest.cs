using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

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

    public sealed class TestDialog : DialogBase
    {
        [Parameter]
        public bool RenderDialog { get; set; } = true;

        public int Opened { get; private set; }

        public bool? ShownWhenOpened { get; private set; }

        public Action? WhenShown { get; set; }

        protected override void OnOpen()
        {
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

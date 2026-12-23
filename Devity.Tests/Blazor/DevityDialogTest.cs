using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Devity.Tests.Blazor;

public class DevityDialogTest
{
    private const string FocusTrapModule = "./_content/Devity.Blazor/devity-focus-trap.js";
    private const string FocusElement = "Blazor._internal.domWrapper.focus";
    private const string DialogModule = "./_content/Devity.Blazor/devity-dialog.js";

    [Test]
    public async Task ShowRendersDialogContent()
    {
        using var ctx = new Bunit.TestContext();
        SetupDialogJavascript(ctx);

        var cut = ctx.RenderComponent<DevityDialog>(parameters => parameters
            .Add(p => p.Title, "Confirm action")
            .AddChildContent("Dialog body"));

        await cut.InvokeAsync(cut.Instance.Show);

        Assert.That(cut.Instance.IsOpen, Is.True);
        Assert.That(cut.Instance.IsShown, Is.True);
        Assert.That(cut.Markup, Does.Contain("Confirm action"));
        Assert.That(cut.Markup, Does.Contain("Dialog body"));
        Assert.That(cut.Find("[role=dialog]"), Is.Not.Null);
    }

    [Test]
    public async Task CancelInvokesCallbacksAndCloses()
    {
        using var ctx = new Bunit.TestContext();
        SetupDialogJavascript(ctx);
        var cancelled = false;
        var closed = false;

        var cut = ctx.RenderComponent<DevityDialog>(parameters => parameters
            .Add(p => p.Title, "Confirm action")
            .Add(p => p.AnimationMilliseconds, 1)
            .Add(p => p.OnCancel, () => cancelled = true)
            .Add(p => p.OnClose, () => closed = true)
            .AddChildContent("Dialog body"));

        await cut.InvokeAsync(cut.Instance.Show);
        await cut.Find("button[aria-label=Close]").ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        Assert.That(cancelled, Is.True);
        Assert.That(closed, Is.True);
        Assert.That(cut.Instance.IsOpen, Is.False);
    }

    [Test]
    public async Task SubmitInvokesSubmitAttemptedWithoutClosing()
    {
        using var ctx = new Bunit.TestContext();
        SetupDialogJavascript(ctx);
        var submitted = false;

        var cut = ctx.RenderComponent<DevityDialog>(parameters => parameters
            .Add(p => p.Title, "Confirm action")
            .Add(p => p.OnSubmitAttempted, () => submitted = true)
            .AddChildContent("Dialog body"));

        await cut.InvokeAsync(cut.Instance.Show);
        await cut.FindAll("button").Last().ClickAsync(new Microsoft.AspNetCore.Components.Web.MouseEventArgs());

        Assert.That(submitted, Is.True);
        Assert.That(cut.Instance.IsOpen, Is.True);
    }

    // Lifecycle, markup, mouse and Escape: unchanged since before the Ticky-driven changes.

    [Test]
    public void NothingRendersBeforeShow()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderDialog(ctx);

        Assert.That(cut.Markup.Trim(), Is.Empty);
        Assert.That(cut.Instance.IsOpen, Is.False);
        Assert.That(cut.Instance.IsShown, Is.False);
    }

    [Test]
    public async Task OnShownRunsOnceTheDialogIsShown()
    {
        using var ctx = new Bunit.TestContext();
        var seen = new List<string>();
        IRenderedComponent<DevityDialog>? cut = null;
        cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.OnShown, () => seen.Add($"shown open={cut!.Instance.IsOpen} shown={cut.Instance.IsShown}")));

        await cut.InvokeAsync(cut.Instance.Show);

        Assert.That(seen, Is.EqualTo(new[] { "shown open=True shown=True" }));
        Assert.That(cut.Find(".devity-dialog-overlay").GetAttribute("data-active"), Is.EqualTo("True"));
        Assert.That(cut.Find("[role=dialog]").GetAttribute("data-active"), Is.EqualTo("True"));
    }

    [Test]
    public async Task ShowWhileShownInvokesOnShownAgain()
    {
        using var ctx = new Bunit.TestContext();
        var shownCount = 0;
        var cut = RenderDialog(ctx, parameters => parameters.Add(p => p.OnShown, () => shownCount++));

        await cut.InvokeAsync(cut.Instance.Show);
        await cut.InvokeAsync(cut.Instance.Show);

        Assert.That(shownCount, Is.EqualTo(2));
        Assert.That(cut.FindAll(".devity-dialog-overlay"), Has.Count.EqualTo(1));
    }

    [Test]
    public async Task CancelInvokesOnCancelWhileShownThenClosesAndInvokesOnClose()
    {
        using var ctx = new Bunit.TestContext();
        var seen = new List<string>();
        IRenderedComponent<DevityDialog>? cut = null;
        cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.OnCancel, () => seen.Add($"cancel shown={cut!.Instance.IsShown}"))
            .Add(p => p.OnClose, () => seen.Add($"close open={cut!.Instance.IsOpen}")));

        await cut.InvokeAsync(cut.Instance.Show);
        await cut.InvokeAsync(cut.Instance.Cancel);

        Assert.That(seen, Is.EqualTo(new[] { "cancel shown=True", "close open=False" }));
        Assert.That(cut.Markup.Trim(), Is.Empty);
    }

    [Test]
    public async Task OnCloseRunsOnlyAfterTheCloseAnimation()
    {
        using var ctx = new Bunit.TestContext();
        var closed = false;
        var cut = RenderDialog(ctx, parameters => parameters.Add(p => p.OnClose, () => closed = true), animationMilliseconds: 400);
        await cut.InvokeAsync(cut.Instance.Show);

        var closing = cut.InvokeAsync(cut.Instance.Close);
        cut.WaitForState(() => !cut.Instance.IsShown);

        Assert.That(closing.IsCompleted, Is.False);
        Assert.That(closed, Is.False);
        Assert.That(cut.Instance.IsOpen, Is.True);
        Assert.That(cut.Find(".devity-dialog-overlay").GetAttribute("data-active"), Is.EqualTo("False"));
        Assert.That(cut.Find("[role=dialog]").GetAttribute("data-active"), Is.EqualTo("False"));

        await closing;

        Assert.That(closed, Is.True);
        Assert.That(cut.Instance.IsOpen, Is.False);
        Assert.That(cut.Markup.Trim(), Is.Empty);
    }

    [Test]
    public async Task CloseWhenNotOpenDoesNothing()
    {
        using var ctx = new Bunit.TestContext();
        var closed = false;
        var cut = RenderDialog(ctx, parameters => parameters.Add(p => p.OnClose, () => closed = true));

        await cut.InvokeAsync(cut.Instance.Close);

        Assert.That(closed, Is.False);
        Assert.That(cut.Instance.IsOpen, Is.False);
        Assert.That(ctx.JSInterop.Invocations, Is.Empty);
    }

    [Test]
    public async Task CancelWhenNotOpenStillInvokesOnCancel()
    {
        using var ctx = new Bunit.TestContext();
        var cancelled = false;
        var closed = false;
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.OnCancel, () => cancelled = true)
            .Add(p => p.OnClose, () => closed = true));

        await cut.InvokeAsync(cut.Instance.Cancel);

        Assert.That(cancelled, Is.True);
        Assert.That(closed, Is.False);
    }

    [Test]
    public async Task CancelButtonInFooterCancels()
    {
        using var ctx = new Bunit.TestContext();
        var cancelled = false;
        var cut = RenderDialog(ctx, parameters => parameters.Add(p => p.OnCancel, () => cancelled = true));
        await cut.InvokeAsync(cut.Instance.Show);

        await cut.Find(".devity-dialog-cancel-button").ClickAsync(new MouseEventArgs());

        Assert.That(cancelled, Is.True);
        Assert.That(cut.Instance.IsOpen, Is.False);
    }

    [Test]
    public async Task ASecondSubmitIsIgnoredWhileTheFirstRuns()
    {
        using var ctx = new Bunit.TestContext();
        var submitCount = 0;
        var pending = new TaskCompletionSource();
        var cut = RenderDialog(ctx, parameters => parameters.Add(p => p.OnSubmitAttempted, () =>
        {
            submitCount++;
            return pending.Task;
        }));
        await cut.InvokeAsync(cut.Instance.Show);

        var first = cut.InvokeAsync(cut.Instance.Submit);
        cut.WaitForState(() => cut.Instance.IsSubmitting);
        var second = cut.InvokeAsync(cut.Instance.Submit);

        Assert.That(second.IsCompleted, Is.True);
        Assert.That(submitCount, Is.EqualTo(1));
        Assert.That(cut.Find(".devity-dialog-cancel-button").HasAttribute("disabled"), Is.True);
        Assert.That(cut.Find(".devity-dialog-submit-button").HasAttribute("disabled"), Is.True);
        var spinner = cut.Find(".devity-dialog-submit-button .devity-dialog-spinner");
        Assert.That(spinner.GetAttribute("role"), Is.EqualTo("status"));
        Assert.That(spinner.GetAttribute("aria-label"), Is.EqualTo("Loading"));
        Assert.That(cut.Find(".devity-dialog-submit-button").TextContent.Trim(), Is.Empty);

        pending.SetResult();
        await first;

        Assert.That(cut.Instance.IsSubmitting, Is.False);
        Assert.That(cut.Find(".devity-dialog-submit-button").HasAttribute("disabled"), Is.False);
        Assert.That(cut.Find(".devity-dialog-submit-button").TextContent.Trim(), Is.EqualTo("Submit"));
        Assert.That(cut.FindAll(".devity-dialog-spinner"), Is.Empty);
    }

    [Test]
    public async Task SubmitEndsEvenWhenOnSubmitAttemptedThrows()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.OnSubmitAttempted, () => throw new InvalidOperationException("Save failed")));
        await cut.InvokeAsync(cut.Instance.Show);

        Assert.That(async () => await cut.InvokeAsync(cut.Instance.Submit), Throws.InvalidOperationException);

        Assert.That(cut.Instance.IsSubmitting, Is.False);
        Assert.That(cut.Find(".devity-dialog-submit-button").HasAttribute("disabled"), Is.False);
        Assert.That(cut.Instance.IsOpen, Is.True);
    }

    [TestCase(".devity-dialog-overlay")]
    [TestCase("#field")]
    public async Task EscapeCancelsAndCloses(string target)
    {
        using var ctx = new Bunit.TestContext();
        var cancelled = false;
        var closed = false;
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.OnCancel, () => cancelled = true)
            .Add(p => p.OnClose, () => closed = true));
        await cut.InvokeAsync(cut.Instance.Show);

        await cut.Find(target).KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });

        Assert.That(cancelled, Is.True);
        Assert.That(closed, Is.True);
        Assert.That(cut.Instance.IsOpen, Is.False);
    }

    [Test]
    public async Task EscapeDoesNothingWithoutCloseOnEscape()
    {
        using var ctx = new Bunit.TestContext();
        var cancelled = false;
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.CloseOnEscape, false)
            .Add(p => p.OnCancel, () => cancelled = true));
        await cut.InvokeAsync(cut.Instance.Show);

        await cut.Find("#field").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });

        Assert.That(cancelled, Is.False);
        Assert.That(cut.Instance.IsShown, Is.True);
    }

    [Test]
    public async Task EnterDoesNothingWithoutSubmitOnEnter()
    {
        using var ctx = new Bunit.TestContext();
        var submitted = false;
        var module = ctx.JSInterop.SetupModule(DialogModule);
        var cut = RenderDialog(ctx, parameters => parameters.Add(p => p.OnSubmitAttempted, () => submitted = true));
        await cut.InvokeAsync(cut.Instance.Show);

        await cut.Find("#field").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });
        await cut.InvokeAsync(cut.Instance.SubmitFromEnterInField);

        Assert.That(submitted, Is.False);
        Assert.That(module.Invocations["submitOnEnterFromFields"], Is.Empty);
        Assert.That(ctx.JSInterop.Invocations.Select(i => i.Identifier), Does.Not.Contain(FocusElement));
    }

    [Test]
    public async Task OtherKeysDoNothing()
    {
        using var ctx = new Bunit.TestContext();
        var calls = 0;
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.SubmitOnEnter, true)
            .Add(p => p.OnSubmitAttempted, () => calls++)
            .Add(p => p.OnCancel, () => calls++));
        await cut.InvokeAsync(cut.Instance.Show);

        await cut.Find("#field").KeyDownAsync(new KeyboardEventArgs { Key = "a" });
        await cut.Find("#field").KeyDownAsync(new KeyboardEventArgs { Key = "Tab" });

        Assert.That(calls, Is.Zero);
        Assert.That(cut.Instance.IsShown, Is.True);
    }

    [Test]
    public async Task MouseDownOnTheOverlayCancels()
    {
        using var ctx = new Bunit.TestContext();
        var cancelled = false;
        var cut = RenderDialog(ctx, parameters => parameters.Add(p => p.OnCancel, () => cancelled = true));
        await cut.InvokeAsync(cut.Instance.Show);

        await cut.Find(".devity-dialog-overlay").MouseDownAsync(new MouseEventArgs());

        Assert.That(cancelled, Is.True);
        Assert.That(cut.Instance.IsOpen, Is.False);
    }

    [Test]
    public async Task MouseDownOnTheOverlayDoesNothingWithoutCloseOnOverlayClick()
    {
        using var ctx = new Bunit.TestContext();
        var cancelled = false;
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.CloseOnOverlayClick, false)
            .Add(p => p.OnCancel, () => cancelled = true));
        await cut.InvokeAsync(cut.Instance.Show);

        await cut.Find(".devity-dialog-overlay").MouseDownAsync(new MouseEventArgs());

        Assert.That(cancelled, Is.False);
        Assert.That(cut.Instance.IsShown, Is.True);
    }

    [TestCase("[role=dialog]")]
    [TestCase("#field")]
    [TestCase(".devity-dialog-title")]
    public async Task MouseDownInsideThePanelDoesNotCancel(string target)
    {
        using var ctx = new Bunit.TestContext();
        var cancelled = false;
        var cut = RenderDialog(ctx, parameters => parameters.Add(p => p.OnCancel, () => cancelled = true));
        await cut.InvokeAsync(cut.Instance.Show);

        try
        {
            await cut.Find(target).MouseDownAsync(new MouseEventArgs());
        }
        catch (MissingEventHandlerException)
        {
            // The panel stops mousedown from reaching the overlay, so nothing handles it.
        }

        Assert.That(cancelled, Is.False);
        Assert.That(cut.Instance.IsShown, Is.True);
    }

    [Test]
    public async Task RendersTheDefaultMarkup()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderDialog(ctx);
        await cut.InvokeAsync(cut.Instance.Show);

        var overlay = cut.Find(".devity-dialog-overlay");
        Assert.That(overlay.TagName, Is.EqualTo("DIV"));
        Assert.That(overlay.ClassName, Is.EqualTo("devity-dialog-overlay"));
        Assert.That(overlay.GetAttribute("tabindex"), Is.EqualTo("-1"));
        Assert.That(overlay.HasAttribute("id"), Is.False);

        var panel = cut.Find("[role=dialog]");
        Assert.That(panel.ParentElement!.ClassName, Is.EqualTo("devity-dialog-overlay"));
        Assert.That(panel.TagName, Is.EqualTo("DIV"));
        Assert.That(panel.ClassName, Is.EqualTo("devity-dialog-panel"));
        Assert.That(panel.GetAttribute("aria-modal"), Is.EqualTo("true"));
        // Focusable by script only, for a dialog that opens without a field to focus.
        Assert.That(panel.GetAttribute("tabindex"), Is.EqualTo("-1"));

        var title = cut.Find("section.devity-dialog-header h5.devity-dialog-title");
        Assert.That(title.TextContent, Is.EqualTo("Confirm action"));
        Assert.That(title.Id, Does.StartWith("devity-dialog-title-"));
        Assert.That(panel.GetAttribute("aria-labelledby"), Is.EqualTo(title.Id));
        Assert.That(panel.HasAttribute("aria-label"), Is.False);

        var close = cut.Find("section.devity-dialog-header button.devity-dialog-close-button");
        Assert.That(close.GetAttribute("type"), Is.EqualTo("button"));
        Assert.That(close.GetAttribute("title"), Is.EqualTo("Close"));
        Assert.That(close.GetAttribute("aria-label"), Is.EqualTo("Close"));
        Assert.That(close.QuerySelector("svg[aria-hidden=true]"), Is.Not.Null);

        var body = cut.Find("section.devity-dialog-body");
        Assert.That(body.GetAttribute("tabindex"), Is.EqualTo("-1"));
        Assert.That(body.QuerySelector("#field"), Is.Not.Null);

        var buttons = cut.FindAll("section.devity-dialog-footer button");
        Assert.That(buttons.Select(b => b.ClassName), Is.EqualTo(new[] { "devity-dialog-cancel-button", "devity-dialog-submit-button" }));
        Assert.That(buttons.Select(b => b.GetAttribute("type")), Is.EqualTo(new[] { "button", "button" }));
        Assert.That(buttons.Select(b => b.TextContent.Trim()), Is.EqualTo(new[] { "Cancel", "Submit" }));
        Assert.That(buttons.Any(b => b.HasAttribute("disabled")), Is.False);

        Assert.That(panel.Children.Select(c => c.ClassName), Is.EqualTo(new[] { "devity-dialog-header", "devity-dialog-body", "devity-dialog-footer" }));
    }

    [Test]
    public async Task HeaderFooterAndCloseButtonCanBeLeftOut()
    {
        using var ctx = new Bunit.TestContext();
        var withoutHeaderAndFooter = RenderDialog(ctx, parameters => parameters
            .Add(p => p.ShowHeader, false)
            .Add(p => p.ShowFooter, false));
        var withoutCloseButton = RenderDialog(ctx, parameters => parameters.Add(p => p.ShowCloseButton, false));

        await withoutHeaderAndFooter.InvokeAsync(withoutHeaderAndFooter.Instance.Show);
        await withoutCloseButton.InvokeAsync(withoutCloseButton.Instance.Show);

        Assert.That(withoutHeaderAndFooter.FindAll(".devity-dialog-header, .devity-dialog-footer, button"), Is.Empty);
        Assert.That(withoutHeaderAndFooter.Find("[role=dialog]").Children.Single().ClassName, Is.EqualTo("devity-dialog-body"));
        Assert.That(withoutCloseButton.FindAll(".devity-dialog-close-button"), Is.Empty);
        Assert.That(withoutCloseButton.Find(".devity-dialog-title").TextContent, Is.EqualTo("Confirm action"));
        Assert.That(withoutCloseButton.FindAll(".devity-dialog-footer button"), Has.Count.EqualTo(2));
    }

    [Test]
    public async Task CustomContentReplacesTheDefaults()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.HeaderContent, "<h2 class=\"custom-header\">Custom</h2>")
            .Add(p => p.FooterContent, "<button type=\"button\" class=\"custom-footer\">Only</button>")
            .Add(p => p.CloseButtonContent, "<span class=\"custom-x\">x</span>"));

        await cut.InvokeAsync(cut.Instance.Show);

        Assert.That(cut.FindAll(".devity-dialog-title"), Is.Empty);
        Assert.That(cut.Find(".devity-dialog-header .custom-header").TextContent, Is.EqualTo("Custom"));
        Assert.That(cut.Find(".devity-dialog-close-button .custom-x"), Is.Not.Null);
        Assert.That(cut.FindAll(".devity-dialog-close-button svg"), Is.Empty);
        Assert.That(cut.FindAll(".devity-dialog-footer button").Select(b => b.ClassName), Is.EqualTo(new[] { "custom-footer" }));
    }

    [TestCase(false, false, "", "devity-dialog-panel")]
    [TestCase(true, false, "", "devity-dialog-panel devity-dialog-panel-large")]
    [TestCase(false, true, "", "devity-dialog-panel devity-dialog-panel-full-width")]
    [TestCase(true, true, "", "devity-dialog-panel devity-dialog-panel-full-width")]
    [TestCase(true, false, "my-panel other", "devity-dialog-panel devity-dialog-panel-large my-panel other")]
    [TestCase(false, false, "  ", "devity-dialog-panel")]
    public async Task PanelClassesComeFromLargeFullWidthAndClass(bool large, bool fullWidth, string @class, string expected)
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.Large, large)
            .Add(p => p.FullWidth, fullWidth)
            .Add(p => p.Class, @class));

        await cut.InvokeAsync(cut.Instance.Show);

        Assert.That(cut.Find("[role=dialog]").GetAttribute("class"), Is.EqualTo(expected));
    }

    [Test]
    public async Task DangerSubmitAndOverlayClassAddClasses()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.DangerSubmit, true)
            .Add(p => p.OverlayClass, "my-overlay"));

        await cut.InvokeAsync(cut.Instance.Show);

        Assert.That(cut.Find("button.devity-dialog-submit-button").GetAttribute("class"), Is.EqualTo("devity-dialog-submit-button devity-dialog-submit-button-danger"));
        Assert.That(cut.Find(".devity-dialog-overlay").GetAttribute("class"), Is.EqualTo("devity-dialog-overlay my-overlay"));
    }

    [Test]
    public async Task IdAndOtherAttributesGoOnTheOverlay()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.Id, "my-dialog")
            .AddUnmatched("data-test", "dialog")
            .AddUnmatched("style", "--devity-dialog-z-index: 2000"));

        await cut.InvokeAsync(cut.Instance.Show);

        var overlay = cut.Find(".devity-dialog-overlay");
        Assert.That(overlay.Id, Is.EqualTo("my-dialog"));
        Assert.That(overlay.GetAttribute("data-test"), Is.EqualTo("dialog"));
        Assert.That(overlay.GetAttribute("style"), Is.EqualTo("--devity-dialog-z-index: 2000"));
        Assert.That(cut.Find("[role=dialog]").HasAttribute("data-test"), Is.False);
    }

    [Test]
    public async Task NotifyOverlayOpenLetsTheBodyOverflow()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderDialog(ctx);
        await cut.InvokeAsync(cut.Instance.Show);

        await cut.InvokeAsync(() => cut.Instance.NotifyOverlayOpen(true));
        Assert.That(cut.Find("[role=dialog]").ClassList, Does.Contain("devity-dialog-panel-overlay-open"));

        await cut.InvokeAsync(() => cut.Instance.NotifyOverlayOpen(false));
        Assert.That(cut.Find("[role=dialog]").ClassList, Does.Not.Contain("devity-dialog-panel-overlay-open"));
    }

    [Test]
    public async Task DefaultTextsAreLocalized()
    {
        var originalCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("sk");
            using var ctx = new Bunit.TestContext();
            ctx.Services.AddLocalization();
            var pending = new TaskCompletionSource();
            var cut = RenderDialog(ctx, parameters => parameters.Add(p => p.OnSubmitAttempted, () => pending.Task));
            await cut.InvokeAsync(cut.Instance.Show);

            Assert.That(cut.Find(".devity-dialog-cancel-button").TextContent.Trim(), Is.EqualTo("Zrušiť"));
            Assert.That(cut.Find(".devity-dialog-submit-button").TextContent.Trim(), Is.EqualTo("Potvrdiť"));
            Assert.That(cut.Find(".devity-dialog-close-button").GetAttribute("aria-label"), Is.EqualTo("Zavrieť"));
            Assert.That(cut.Find(".devity-dialog-close-button").GetAttribute("title"), Is.EqualTo("Zavrieť"));

            var submitting = cut.InvokeAsync(cut.Instance.Submit);
            cut.WaitForState(() => cut.Instance.IsSubmitting);
            Assert.That(cut.Find(".devity-dialog-spinner").GetAttribute("aria-label"), Is.EqualTo("Načítava sa"));
            pending.SetResult();
            await submitting;
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalCulture;
        }
    }

    [Test]
    public async Task TextParametersOverrideTheLocalizedDefaults()
    {
        var originalCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo("sk");
            using var ctx = new Bunit.TestContext();
            ctx.Services.AddLocalization();
            var cut = RenderDialog(ctx, parameters => parameters
                .Add(p => p.CancelButtonText, "Dismiss")
                .Add(p => p.SubmitButtonText, "Save")
                .Add(p => p.CloseButtonTitle, "Shut"));

            await cut.InvokeAsync(cut.Instance.Show);

            Assert.That(cut.Find(".devity-dialog-cancel-button").TextContent.Trim(), Is.EqualTo("Dismiss"));
            Assert.That(cut.Find(".devity-dialog-submit-button").TextContent.Trim(), Is.EqualTo("Save"));
            Assert.That(cut.Find(".devity-dialog-close-button").GetAttribute("aria-label"), Is.EqualTo("Shut"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalCulture;
        }
    }

    [Test]
    public async Task MouseDownOnTheOverlayOfADialogInsideAnotherClosesOnlyThatOne()
    {
        using var ctx = new Bunit.TestContext();
        var (outer, inner) = RenderNestedDialogs(ctx, _ => { });

        await outer.InvokeAsync(outer.Instance.Show);
        await outer.InvokeAsync(inner().Show);
        await outer.FindAll(".devity-dialog-overlay")[1].MouseDownAsync(new MouseEventArgs());

        Assert.That(inner().IsOpen, Is.False);
        Assert.That(outer.Instance.IsShown, Is.True);
    }

    // Accessible name.

    [Test]
    public async Task WithoutItsTitleOnThePageTheDialogIsNamedByTitle()
    {
        using var ctx = new Bunit.TestContext();
        var withoutHeader = RenderDialog(ctx, parameters => parameters.Add(p => p.ShowHeader, false));
        var withHeaderContent = RenderDialog(ctx, parameters => parameters.Add(p => p.HeaderContent, "<h2>Custom</h2>"));

        await withoutHeader.InvokeAsync(withoutHeader.Instance.Show);
        await withHeaderContent.InvokeAsync(withHeaderContent.Instance.Show);

        foreach (var cut in new[] { withoutHeader, withHeaderContent })
        {
            var panel = cut.Find("[role=dialog]");
            Assert.That(panel.HasAttribute("aria-labelledby"), Is.False);
            Assert.That(panel.GetAttribute("aria-label"), Is.EqualTo("Confirm action"));
        }
    }

    [Test]
    public async Task NoAccessibleNameWithoutATitle()
    {
        using var ctx = new Bunit.TestContext();
        var withHeader = RenderDialog(ctx, title: " ");
        var withoutHeader = RenderDialog(ctx, parameters => parameters.Add(p => p.ShowHeader, false), title: "");

        await withHeader.InvokeAsync(withHeader.Instance.Show);
        await withoutHeader.InvokeAsync(withoutHeader.Instance.Show);

        foreach (var cut in new[] { withHeader, withoutHeader })
        {
            Assert.That(cut.Find("[role=dialog]").HasAttribute("aria-labelledby"), Is.False);
            Assert.That(cut.Find("[role=dialog]").HasAttribute("aria-label"), Is.False);
        }

        Assert.That(withHeader.Find(".devity-dialog-title"), Is.Not.Null);
    }

    // Focus: on open, the first field, or else the dialog itself; on close, back to what had it before.

    [Test]
    public async Task ShowActivatesTheFocusTrapOnTheFirstFieldOrElseThePanelAndCloseDeactivatesIt()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderDialog(ctx);
        var module = ctx.JSInterop.SetupModule(FocusTrapModule);

        await cut.InvokeAsync(cut.Instance.Show);

        var activate = module.Invocations["activateFocusTrap"].Single();
        Assert.That(activate.Arguments, Has.Count.EqualTo(3));
        Assert.That(activate.Arguments[0], Is.TypeOf<ElementReference>());
        Assert.That(activate.Arguments[1], Is.True);
        // The panel takes focus for the trap, not the trap's own element (the overlay).
        Assert.That(activate.Arguments[2], Is.TypeOf<ElementReference>());
        Assert.That(((ElementReference)activate.Arguments[2]!).Id,
            Is.Not.Null.And.Not.EqualTo(((ElementReference)activate.Arguments[0]!).Id));
        Assert.That(module.Invocations["deactivateFocusTrap"], Is.Empty);

        await cut.InvokeAsync(cut.Instance.Close);

        // Once when the dialog hides, again when the trap is removed with it.
        Assert.That(module.Invocations["deactivateFocusTrap"], Has.Count.EqualTo(2));
        Assert.That(module.Invocations["activateFocusTrap"], Has.Count.EqualTo(1));
    }

    [Test]
    public async Task WithoutFocusFirstFieldThePanelTakesFocusEvenWithAField()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderDialog(ctx, parameters => parameters.Add(p => p.FocusFirstField, false));
        var module = ctx.JSInterop.SetupModule(FocusTrapModule);

        await cut.InvokeAsync(cut.Instance.Show);

        var activate = module.Invocations["activateFocusTrap"].Single();
        Assert.That(activate.Arguments, Has.Count.EqualTo(4));
        Assert.That(activate.Arguments[1], Is.True);
        Assert.That(activate.Arguments[2], Is.TypeOf<ElementReference>());
        Assert.That(activate.Arguments[3], Is.False);
    }

    [Test]
    public async Task ShowRemembersFocusBeforeTheDialogTakesIt()
    {
        using var ctx = new Bunit.TestContext();
        IRenderedComponent<DevityDialog>? cut = null;
        var seen = new List<string>();
        var focusTrap = ctx.JSInterop.SetupModule(FocusTrapModule);
        var module = ctx.JSInterop.SetupModule(DialogModule);
        module.SetupVoid("rememberFocus", _ =>
        {
            seen.Add($"remember open={cut!.Instance.IsOpen} shown={cut.Instance.IsShown} trap={focusTrap.Invocations["activateFocusTrap"].Count}");
            return true;
        }).SetVoidResult();
        cut = RenderDialog(ctx);

        await cut.InvokeAsync(cut.Instance.Show);
        await cut.InvokeAsync(cut.Instance.Show);

        Assert.That(seen, Is.EqualTo(new[] { "remember open=True shown=False trap=0" }));
        Assert.That(module.Invocations["rememberFocus"].Single().Arguments.Single(), Is.TypeOf<ElementReference>());
        Assert.That(module.Invocations["returnFocus"], Is.Empty);
    }

    [Test]
    public async Task CloseGivesFocusBackAsTheDialogHidesBeforeOnClose()
    {
        using var ctx = new Bunit.TestContext();
        IRenderedComponent<DevityDialog>? cut = null;
        var seen = new List<string>();
        var module = ctx.JSInterop.SetupModule(DialogModule);
        module.SetupVoid("returnFocus", _ =>
        {
            // Only the instance here: rendered markup can't be read while the renderer is busy.
            seen.Add($"return open={cut!.Instance.IsOpen} shown={cut.Instance.IsShown}");
            return true;
        }).SetVoidResult();
        cut = RenderDialog(ctx, parameters => parameters.Add(p => p.OnClose, () => seen.Add("close")));

        await cut.InvokeAsync(cut.Instance.Show);
        await cut.Find(".devity-dialog-cancel-button").ClickAsync(new MouseEventArgs());

        Assert.That(seen, Is.EqualTo(new[] { "return open=True shown=False", "close" }));
        Assert.That(module.Invocations["returnFocus"].Single().Arguments.Single(), Is.TypeOf<ElementReference>());
    }

    [Test]
    public async Task FocusIsRememberedWithTheCurrentPanelWhenOpenedFromAClickHandler()
    {
        using var ctx = new Bunit.TestContext();
        SetupDialogJavascript(ctx);
        var module = ctx.JSInterop.SetupModule(DialogModule);
        DevityDialog? dialog = null;

        // An event handler holds back renders until it yields, so Show starts before its panel is on the page.
        var cut = ctx.Render(builder =>
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "id", "open");
            builder.AddAttribute(2, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => dialog!.Show()));
            builder.CloseElement();
            builder.OpenComponent<DevityDialog>(3);
            builder.AddAttribute(4, nameof(DevityDialog.Title), "Dialog");
            builder.AddAttribute(5, nameof(DevityDialog.AnimationMilliseconds), 1);
            builder.AddAttribute(6, nameof(DevityDialog.ChildContent), (RenderFragment)(content => content.AddMarkupContent(0, "<p>Body</p>")));
            builder.AddComponentReferenceCapture(7, component => dialog = (DevityDialog)component);
            builder.CloseComponent();
        });

        await cut.Find("#open").ClickAsync(new MouseEventArgs());
        cut.WaitForState(() => dialog!.IsShown);
        await cut.InvokeAsync(dialog!.Close);
        await cut.Find("#open").ClickAsync(new MouseEventArgs());
        cut.WaitForState(() => dialog!.IsShown);

        var remembered = module.Invocations["rememberFocus"].Select(i => ((ElementReference)i.Arguments[0]!).Id).ToList();
        Assert.That(remembered, Has.Count.EqualTo(2));
        Assert.That(remembered, Is.Unique);
        Assert.That(remembered, Has.None.Null);
        Assert.That(((ElementReference)module.Invocations["returnFocus"].Single().Arguments[0]!).Id, Is.EqualTo(remembered[0]));
    }

    [Test]
    public async Task CloseStillClosesWhenTheCircuitIsGone()
    {
        using var ctx = new Bunit.TestContext();
        var closed = false;
        var module = ctx.JSInterop.SetupModule(DialogModule);
        module.SetupVoid("returnFocus", _ => true).SetException(new JSDisconnectedException("The circuit is gone."));
        var cut = RenderDialog(ctx, parameters => parameters.Add(p => p.OnClose, () => closed = true));
        await cut.InvokeAsync(cut.Instance.Show);

        await cut.InvokeAsync(cut.Instance.Close);

        Assert.That(closed, Is.True);
        Assert.That(cut.Instance.IsOpen, Is.False);
    }

    [Test]
    public async Task CloseAfterThePageWasLeftDoesNotCallTheDisposedScript()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderDialog(ctx);
        var dialog = cut.Instance;
        await cut.InvokeAsync(dialog.Show);
        var imports = ImportsOf(ctx, DialogModule);

        // As when the user navigates away while the confirmed action still runs, and it closes the dialog after.
        ctx.DisposeComponents();
        await ctx.Renderer.Dispatcher.InvokeAsync(dialog.Close);

        Assert.That(ctx.JSInterop.Invocations.Count(i => i.Identifier == "returnFocus"), Is.Zero);
        Assert.That(ImportsOf(ctx, DialogModule), Is.EqualTo(imports));
        Assert.That(dialog.IsOpen, Is.False);
    }

    [Test]
    public async Task CloseStillClosesWhenTheScriptIsDisposedMeanwhile()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderDialog(ctx);
        var module = ctx.JSInterop.SetupModule(DialogModule);
        module.Mode = JSRuntimeMode.Loose;
        module.SetupVoid("returnFocus", _ => true).SetException(new ObjectDisposedException("JSObjectReference"));
        await cut.InvokeAsync(cut.Instance.Show);

        await cut.InvokeAsync(cut.Instance.Close);

        Assert.That(cut.Instance.IsOpen, Is.False);
    }

    [Test]
    public async Task ShowAndCloseWorkWhilePrerendering()
    {
        using var ctx = new Bunit.TestContext();
        var closed = false;
        SetupDialogJavascript(ctx);
        ctx.Services.AddSingleton<IJSRuntime>(new PrerenderingDialogScript(ctx.JSInterop.JSRuntime));
        var cut = RenderDialog(ctx, parameters => parameters.Add(p => p.OnClose, () => closed = true));

        await cut.InvokeAsync(cut.Instance.Show);

        Assert.That(cut.Instance.IsShown, Is.True);
        Assert.That(cut.Markup, Does.Contain("Dialog body"));

        await cut.InvokeAsync(cut.Instance.Close);

        Assert.That(closed, Is.True);
        Assert.That(cut.Instance.IsOpen, Is.False);
    }

    // Show and Close called while the other is still running.

    [Test]
    public async Task ShowDuringTheCloseAnimationKeepsTheDialogOpen()
    {
        using var ctx = new Bunit.TestContext();
        var closed = 0;
        var module = ctx.JSInterop.SetupModule(DialogModule);
        var cut = RenderDialog(ctx, parameters => parameters.Add(p => p.OnClose, () => closed++), animationMilliseconds: 400);
        await cut.InvokeAsync(cut.Instance.Show);

        var closing = cut.InvokeAsync(cut.Instance.Close);
        cut.WaitForState(() => !cut.Instance.IsShown);
        await cut.InvokeAsync(cut.Instance.Show);
        await closing;

        Assert.That(cut.Instance.IsOpen, Is.True);
        Assert.That(cut.Instance.IsShown, Is.True);
        Assert.That(cut.Find(".devity-dialog-overlay").GetAttribute("data-active"), Is.EqualTo("True"));
        Assert.That(closed, Is.Zero);
        Assert.That(module.Invocations["rememberFocus"], Has.Count.EqualTo(2));
        Assert.That(module.Invocations["returnFocus"], Has.Count.EqualTo(1));

        await cut.InvokeAsync(cut.Instance.Close);

        Assert.That(cut.Instance.IsOpen, Is.False);
        Assert.That(closed, Is.EqualTo(1));
    }

    [Test]
    public async Task CloseWhileOpeningLeavesTheDialogClosed()
    {
        using var ctx = new Bunit.TestContext();
        var shown = 0;
        var closed = 0;
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.OnShown, () => shown++)
            .Add(p => p.OnClose, () => closed++));

        var showing = cut.InvokeAsync(cut.Instance.Show);
        cut.WaitForState(() => cut.Instance.IsOpen);
        await cut.InvokeAsync(cut.Instance.Close);
        await showing;

        Assert.That(cut.Instance.IsOpen, Is.False);
        Assert.That(cut.Instance.IsShown, Is.False);
        Assert.That(cut.Markup.Trim(), Is.Empty);
        Assert.That(shown, Is.Zero);
        Assert.That(closed, Is.EqualTo(1));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task CloseDuringTheCloseAnimationInvokesOnCloseOnce(bool invokeOnCloseBeforeAnimation)
    {
        using var ctx = new Bunit.TestContext();
        var closed = 0;
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.InvokeOnCloseBeforeAnimation, invokeOnCloseBeforeAnimation)
            .Add(p => p.OnClose, () => closed++), animationMilliseconds: 400);
        await cut.InvokeAsync(cut.Instance.Show);

        var first = cut.InvokeAsync(cut.Instance.Close);
        cut.WaitForState(() => !cut.Instance.IsShown);
        var second = cut.InvokeAsync(cut.Instance.Close);
        await Task.WhenAll(first, second);

        Assert.That(closed, Is.EqualTo(1));
        Assert.That(cut.Instance.IsOpen, Is.False);
    }

    // Keys: they stay in the dialog, and with SubmitOnEnter only Enter in a field submits.

    [Test]
    public async Task KeysPressedInTheDialogDoNotReachHandlersAroundIt()
    {
        using var ctx = new Bunit.TestContext();
        SetupDialogJavascript(ctx);
        var keysAround = 0;
        DevityDialog? dialog = null;
        var cut = ctx.Render(builder =>
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "onkeydown", EventCallback.Factory.Create<KeyboardEventArgs>(this, () => keysAround++));
            builder.OpenComponent<DevityDialog>(2);
            builder.AddAttribute(3, nameof(DevityDialog.Title), "Dialog");
            builder.AddAttribute(4, nameof(DevityDialog.AnimationMilliseconds), 1);
            builder.AddAttribute(5, nameof(DevityDialog.ChildContent), (RenderFragment)(content => content.AddMarkupContent(0, "<input id=\"field\" />")));
            builder.AddComponentReferenceCapture(6, component => dialog = (DevityDialog)component);
            builder.CloseComponent();
            builder.CloseElement();
        });
        await cut.InvokeAsync(dialog!.Show);

        await cut.Find("#field").KeyDownAsync(new KeyboardEventArgs { Key = "a" });
        await cut.Find("#field").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });

        Assert.That(keysAround, Is.Zero);
        Assert.That(dialog.IsOpen, Is.False);
    }

    [Test]
    public async Task EscapeInADialogInsideAnotherClosesOnlyThatOne()
    {
        using var ctx = new Bunit.TestContext();
        var (outer, inner) = RenderNestedDialogs(ctx, _ => { });

        await outer.InvokeAsync(outer.Instance.Show);
        await outer.InvokeAsync(inner().Show);
        await outer.Find("#inner-field").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });

        Assert.That(inner().IsOpen, Is.False);
        Assert.That(outer.Instance.IsShown, Is.True);

        await outer.Find("#outer-field").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });

        Assert.That(outer.Instance.IsOpen, Is.False);
    }

    // In a browser, Enter on a button also clicks it (its default action, which bUnit doesn't simulate). So when the
    // dialog submitted on any Enter, Enter on the X cancelled and submitted, and Enter on Submit submitted twice.
    [TestCase(".devity-dialog-close-button")]
    [TestCase(".devity-dialog-cancel-button")]
    [TestCase(".devity-dialog-submit-button")]
    [TestCase("[role=dialog]")]
    [TestCase(".devity-dialog-overlay")]
    [TestCase("#field")]
    public async Task SubmitOnEnterLeavesEnterToTheScript(string target)
    {
        using var ctx = new Bunit.TestContext();
        var submitCount = 0;
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.SubmitOnEnter, true)
            .Add(p => p.OnSubmitAttempted, () => submitCount++));
        await cut.InvokeAsync(cut.Instance.Show);

        await cut.Find(target).KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });

        Assert.That(submitCount, Is.Zero);
        Assert.That(ctx.JSInterop.Invocations.Select(i => i.Identifier), Does.Not.Contain(FocusElement));
    }

    [Test]
    public async Task SubmitOnEnterHandsTheBodyToTheScriptWhichSubmitsThroughTheDialog()
    {
        using var ctx = new Bunit.TestContext();
        var submitCount = 0;
        var module = ctx.JSInterop.SetupModule(DialogModule);
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.SubmitOnEnter, true)
            .Add(p => p.OnSubmitAttempted, () => submitCount++));

        await cut.InvokeAsync(cut.Instance.Show);

        var attach = module.Invocations["submitOnEnterFromFields"].Single();
        Assert.That(attach.Arguments[0], Is.TypeOf<ElementReference>());
        var dialog = (DotNetObjectReference<DevityDialog>)attach.Arguments[1]!;
        Assert.That(dialog.Value, Is.SameAs(cut.Instance));

        await cut.InvokeAsync(dialog.Value.SubmitFromEnterInField);

        Assert.That(submitCount, Is.EqualTo(1));
        Assert.That(cut.Instance.IsShown, Is.True);
        // Like a plain Enter, focus leaves the field first, so a value bound on change is committed.
        var focus = ctx.JSInterop.Invocations.Single(i => i.Identifier == FocusElement);
        Assert.That(focus.Arguments[0], Is.TypeOf<ElementReference>());
    }

    [Test]
    public async Task SubmitFromEnterInFieldGivesTheFieldFocusBackWhenTheDialogStaysOpen()
    {
        using var ctx = new Bunit.TestContext();
        var module = ctx.JSInterop.SetupModule(DialogModule);
        var refocusesDuringSubmit = -1;
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.SubmitOnEnter, true)
            .Add(p => p.OnSubmitAttempted, () => refocusesDuringSubmit = module.Invocations["refocusEnterField"].Count));
        await cut.InvokeAsync(cut.Instance.Show);
        var body = (ElementReference)module.Invocations["submitOnEnterFromFields"].Single().Arguments[0]!;

        await cut.InvokeAsync(cut.Instance.SubmitFromEnterInField);

        // The input was refused: the script gives focus back to the field once the submit is over.
        Assert.That(refocusesDuringSubmit, Is.Zero);
        var refocus = module.Invocations["refocusEnterField"].Single();
        Assert.That(((ElementReference)refocus.Arguments[0]!).Id, Is.EqualTo(body.Id));
    }

    [Test]
    public async Task SubmitFromEnterInFieldLeavesFocusAloneWhenTheSubmitClosesTheDialog()
    {
        using var ctx = new Bunit.TestContext();
        var module = ctx.JSInterop.SetupModule(DialogModule);
        DevityDialog? dialog = null;
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.SubmitOnEnter, true)
            .Add(p => p.OnSubmitAttempted, () => dialog!.Close()));
        dialog = cut.Instance;
        await cut.InvokeAsync(cut.Instance.Show);

        await cut.InvokeAsync(cut.Instance.SubmitFromEnterInField);

        Assert.That(cut.Instance.IsShown, Is.False);
        Assert.That(module.Invocations["refocusEnterField"], Is.Empty);
        Assert.That(module.Invocations["returnFocus"], Has.Count.EqualTo(1));
    }

    [Test]
    public async Task SubmitOnEnterHandsTheNewBodyToTheScriptEachTimeTheDialogOpens()
    {
        using var ctx = new Bunit.TestContext();
        var module = ctx.JSInterop.SetupModule(DialogModule);
        var cut = RenderDialog(ctx, parameters => parameters.Add(p => p.SubmitOnEnter, true));

        await cut.InvokeAsync(cut.Instance.Show);
        await cut.InvokeAsync(cut.Instance.Submit);
        await cut.InvokeAsync(cut.Instance.Close);
        await cut.InvokeAsync(cut.Instance.Show);

        Assert.That(module.Invocations["submitOnEnterFromFields"], Has.Count.EqualTo(2));
        Assert.That(ImportsOf(ctx, DialogModule), Is.EqualTo(1));
    }

    [Test]
    public async Task EachDialogInsideAnotherHandsItsOwnBodyToTheScript()
    {
        using var ctx = new Bunit.TestContext();
        var outerSubmits = 0;
        var innerSubmits = 0;
        var module = ctx.JSInterop.SetupModule(DialogModule);
        var (outer, inner) = RenderNestedDialogs(
            ctx,
            parameters => parameters.Add(p => p.SubmitOnEnter, true).Add(p => p.OnSubmitAttempted, () => outerSubmits++),
            builder =>
            {
                builder.AddAttribute(5, nameof(DevityDialog.SubmitOnEnter), true);
                builder.AddAttribute(6, nameof(DevityDialog.OnSubmitAttempted), EventCallback.Factory.Create(this, () => innerSubmits++));
            });

        await outer.InvokeAsync(outer.Instance.Show);
        await outer.InvokeAsync(inner().Show);

        var dialogs = module.Invocations["submitOnEnterFromFields"]
            .Select(i => ((DotNetObjectReference<DevityDialog>)i.Arguments[1]!).Value)
            .ToList();
        Assert.That(dialogs, Is.EqualTo(new[] { outer.Instance, inner() }));

        await outer.InvokeAsync(inner().SubmitFromEnterInField);

        Assert.That(innerSubmits, Is.EqualTo(1));
        Assert.That(outerSubmits, Is.Zero);
    }

    [Test]
    public async Task SubmitFromEnterInFieldDoesNothingOnceTheDialogIsHiding()
    {
        using var ctx = new Bunit.TestContext();
        var submitCount = 0;
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.SubmitOnEnter, true)
            .Add(p => p.OnSubmitAttempted, () => submitCount++), animationMilliseconds: 400);
        await cut.InvokeAsync(cut.Instance.Show);

        var closing = cut.InvokeAsync(cut.Instance.Close);
        cut.WaitForState(() => !cut.Instance.IsShown);
        await cut.InvokeAsync(cut.Instance.SubmitFromEnterInField);
        await closing;

        Assert.That(submitCount, Is.Zero);
    }

    // InvokeOnCloseBeforeAnimation, the one option: when the app's own code runs is the app's choice.

    [Test]
    public async Task InvokeOnCloseBeforeAnimationInvokesOnCloseAsTheDialogStartsClosing()
    {
        using var ctx = new Bunit.TestContext();
        var seen = new List<string>();
        IRenderedComponent<DevityDialog>? cut = null;
        cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.InvokeOnCloseBeforeAnimation, true)
            .Add(p => p.OnCancel, () => seen.Add("cancel"))
            .Add(p => p.OnClose, () => seen.Add($"close open={cut!.Instance.IsOpen} shown={cut.Instance.IsShown}")), animationMilliseconds: 400);
        await cut.InvokeAsync(cut.Instance.Show);

        var cancelling = cut.InvokeAsync(cut.Instance.Cancel);
        cut.WaitForState(() => !cut.Instance.IsShown);

        Assert.That(cancelling.IsCompleted, Is.False);
        Assert.That(seen, Is.EqualTo(new[] { "cancel", "close open=True shown=True" }));

        await cancelling;

        Assert.That(seen, Has.Count.EqualTo(2));
        Assert.That(cut.Instance.IsOpen, Is.False);
    }

    [Test]
    public async Task InvokeOnCloseBeforeAnimationDoesNothingWhenNotOpen()
    {
        using var ctx = new Bunit.TestContext();
        var closed = false;
        var cut = RenderDialog(ctx, parameters => parameters
            .Add(p => p.InvokeOnCloseBeforeAnimation, true)
            .Add(p => p.OnClose, () => closed = true));

        await cut.InvokeAsync(cut.Instance.Close);

        Assert.That(closed, Is.False);
    }

    private static int ImportsOf(Bunit.TestContext ctx, string module) =>
        ctx.JSInterop.Invocations.Count(i => i.Identifier == "import" && Equals(i.Arguments[0], module));

    private static IRenderedComponent<DevityDialog> RenderDialog(
        Bunit.TestContext ctx,
        Action<ComponentParameterCollectionBuilder<DevityDialog>>? configure = null,
        string title = "Confirm action",
        int animationMilliseconds = 1)
    {
        SetupDialogJavascript(ctx);

        return ctx.RenderComponent<DevityDialog>(parameters =>
        {
            parameters
                .Add(p => p.Title, title)
                .Add(p => p.AnimationMilliseconds, animationMilliseconds)
                .Add(p => p.ChildContent, "<p>Dialog body</p><input id=\"field\" />");
            configure?.Invoke(parameters);
        });
    }

    /// <summary>An outer dialog with a second one in its content, as when a dialog opens another from inside it.</summary>
    private static (IRenderedComponent<DevityDialog> Outer, Func<DevityDialog> Inner) RenderNestedDialogs(
        Bunit.TestContext ctx,
        Action<ComponentParameterCollectionBuilder<DevityDialog>> configureOuter,
        Action<Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder>? configureInner = null)
    {
        SetupDialogJavascript(ctx);
        DevityDialog? inner = null;

        var outer = ctx.RenderComponent<DevityDialog>(parameters =>
        {
            parameters
                .Add(p => p.Title, "Outer")
                .Add(p => p.AnimationMilliseconds, 1)
                .Add(p => p.ChildContent, builder =>
                {
                    builder.AddMarkupContent(0, "<input id=\"outer-field\" />");
                    builder.OpenComponent<DevityDialog>(1);
                    builder.AddAttribute(2, nameof(DevityDialog.Title), "Inner");
                    builder.AddAttribute(3, nameof(DevityDialog.AnimationMilliseconds), 1);
                    builder.AddAttribute(4, nameof(DevityDialog.ChildContent), (RenderFragment)(b => b.AddMarkupContent(0, "<input id=\"inner-field\" />")));
                    configureInner?.Invoke(builder);
                    builder.AddComponentReferenceCapture(20, component => inner = (DevityDialog)component);
                    builder.CloseComponent();
                });
            configureOuter(parameters);
        });

        return (outer, () => inner!);
    }

    private static void SetupDialogJavascript(Bunit.TestContext ctx)
    {
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
    }

    /// <summary>
    /// Refuses the dialog's script as Blazor refuses every call into the page while prerendering; other calls (the
    /// focus trap's, which prerendering never makes since it runs no OnAfterRender) go through.
    /// </summary>
    private sealed class PrerenderingDialogScript(IJSRuntime inner) : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            IsDialogScript(identifier, args) ? throw Refused() : inner.InvokeAsync<TValue>(identifier, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            IsDialogScript(identifier, args) ? throw Refused() : inner.InvokeAsync<TValue>(identifier, cancellationToken, args);

        private static bool IsDialogScript(string identifier, object?[]? args) =>
            identifier == "import" && Equals(args?[0], DialogModule);

        private static InvalidOperationException Refused() =>
            new("JavaScript interop calls cannot be issued at this time. This is because the component is being statically rendered.");
    }
}

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace Devity.Tests.Blazor;

public class FocusTrapTest
{
    private const string Module = "./_content/Devity.Blazor/devity-focus-trap.js";

    [Test]
    public void RendersChildContent()
    {
        using var ctx = new Bunit.TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = ctx.RenderComponent<FocusTrap>(parameters => parameters
            .AddChildContent("Focusable content"));

        Assert.That(cut.Markup, Does.Contain("Focusable content"));
    }

    [Test]
    public void RendersAFocusableContainerWithClassAndAttributes()
    {
        using var ctx = new Bunit.TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        var cut = ctx.RenderComponent<FocusTrap>(parameters => parameters
            .Add(p => p.Class, "my-trap")
            .AddUnmatched("data-test", "trap")
            .AddChildContent("<button>Inside</button>"));

        var container = cut.Find("div");
        Assert.That(container.ClassName, Is.EqualTo("my-trap"));
        Assert.That(container.GetAttribute("tabindex"), Is.EqualTo("-1"));
        Assert.That(container.GetAttribute("data-test"), Is.EqualTo("trap"));
    }

    [Test]
    public void ActivatesOnFirstRenderAndFocusesByDefault()
    {
        using var ctx = new Bunit.TestContext();
        var module = SetupModule(ctx);

        var cut = ctx.RenderComponent<FocusTrap>(parameters => parameters.AddChildContent("<button>Inside</button>"));

        var activate = module.Invocations["activateFocusTrap"].Single();
        Assert.That(activate.Arguments, Has.Count.EqualTo(3));
        activate.Arguments[0].ShouldBeElementReferenceTo(cut.Find("div"));
        Assert.That(activate.Arguments[1], Is.True);
        Assert.That(activate.Arguments[2], Is.Null);
    }

    [Test]
    public void PassesFocusOnActivate()
    {
        using var ctx = new Bunit.TestContext();
        var module = SetupModule(ctx);

        ctx.RenderComponent<FocusTrap>(parameters => parameters
            .Add(p => p.FocusOnActivate, false)
            .AddChildContent("<button>Inside</button>"));

        Assert.That(module.Invocations["activateFocusTrap"].Single().Arguments[1], Is.False);
    }

    [Test]
    public void FocusFirstFieldOffIsSentOnlyWhenOff()
    {
        using var ctx = new Bunit.TestContext();
        var module = SetupModule(ctx);

        ctx.RenderComponent<FocusTrap>(parameters => parameters
            .Add(p => p.FocusFirstField, false)
            .AddChildContent("<input />"));

        var activate = module.Invocations["activateFocusTrap"].Single();
        Assert.That(activate.Arguments, Has.Count.EqualTo(4));
        Assert.That(activate.Arguments[3], Is.False);
    }

    [Test]
    public void DoesNotLoadItsScriptWhileInactive()
    {
        using var ctx = new Bunit.TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        ctx.RenderComponent<FocusTrap>(parameters => parameters
            .Add(p => p.Active, false)
            .AddChildContent("<button>Inside</button>"));

        Assert.That(ctx.JSInterop.Invocations, Is.Empty);
    }

    [Test]
    public void DeactivatesWhenActiveTurnsOffAndActivatesAgainWhenItTurnsOn()
    {
        using var ctx = new Bunit.TestContext();
        var module = SetupModule(ctx);
        var cut = ctx.RenderComponent<FocusTrap>(parameters => parameters.AddChildContent("<button>Inside</button>"));

        cut.SetParametersAndRender(parameters => parameters.Add(p => p.Active, false));

        Assert.That(module.Invocations["deactivateFocusTrap"], Has.Count.EqualTo(1));

        cut.SetParametersAndRender(parameters => parameters.Add(p => p.Active, true));

        Assert.That(module.Invocations["activateFocusTrap"], Has.Count.EqualTo(2));
        Assert.That(ctx.JSInterop.Invocations.Count(i => i.Identifier == "import"), Is.EqualTo(1));
    }

    [Test]
    public void OtherRendersDoNotCallTheScript()
    {
        using var ctx = new Bunit.TestContext();
        var module = SetupModule(ctx);
        var cut = ctx.RenderComponent<FocusTrap>(parameters => parameters.AddChildContent("<button>Inside</button>"));

        cut.SetParametersAndRender(parameters => parameters.Add(p => p.Class, "changed"));

        Assert.That(module.Invocations["activateFocusTrap"], Has.Count.EqualTo(1));
        Assert.That(module.Invocations["deactivateFocusTrap"], Is.Empty);
    }

    [Test]
    public void DisposingDeactivates()
    {
        using var ctx = new Bunit.TestContext();
        var module = SetupModule(ctx);
        ctx.RenderComponent<FocusTrap>(parameters => parameters.AddChildContent("<button>Inside</button>"));

        ctx.DisposeComponents();

        Assert.That(module.Invocations["deactivateFocusTrap"], Has.Count.EqualTo(1));
    }

    [Test]
    public void DisposingWithoutEverActivatingCallsNoScript()
    {
        using var ctx = new Bunit.TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.RenderComponent<FocusTrap>(parameters => parameters
            .Add(p => p.Active, false)
            .AddChildContent("<button>Inside</button>"));

        ctx.DisposeComponents();

        Assert.That(ctx.JSInterop.Invocations, Is.Empty);
    }

    [Test]
    public async Task FocusAsyncFocusesAgainWhileActiveEvenWithFocusOnActivateOff()
    {
        using var ctx = new Bunit.TestContext();
        var module = SetupModule(ctx);
        var cut = ctx.RenderComponent<FocusTrap>(parameters => parameters
            .Add(p => p.FocusOnActivate, false)
            .Add(p => p.FocusFirstField, false)
            .AddChildContent("<input>"));

        await cut.InvokeAsync(cut.Instance.FocusAsync);

        var activations = module.Invocations["activateFocusTrap"];
        Assert.That(activations, Has.Count.EqualTo(2));
        Assert.That(activations[0].Arguments[1], Is.False);
        Assert.That(activations[1].Arguments, Has.Count.EqualTo(4));
        activations[1].Arguments[0].ShouldBeElementReferenceTo(cut.Find("div"));
        Assert.That(activations[1].Arguments[1], Is.True);
        Assert.That(activations[1].Arguments[3], Is.False);
        Assert.That(ctx.JSInterop.Invocations.Count(i => i.Identifier == "import"), Is.EqualTo(1));
    }

    [Test]
    public async Task FocusAsyncDoesNothingWhileInactive()
    {
        using var ctx = new Bunit.TestContext();
        var module = SetupModule(ctx);
        var cut = ctx.RenderComponent<FocusTrap>(parameters => parameters.AddChildContent("<input>"));
        cut.SetParametersAndRender(parameters => parameters.Add(p => p.Active, false));

        await cut.InvokeAsync(cut.Instance.FocusAsync);

        Assert.That(module.Invocations["activateFocusTrap"], Has.Count.EqualTo(1));
    }

    [Test]
    public void DisposingAfterTheCircuitIsGoneDoesNotThrow()
    {
        using var ctx = new Bunit.TestContext();
        var module = SetupModule(ctx);
        module.SetupVoid("deactivateFocusTrap", _ => true).SetException(new JSDisconnectedException("The circuit is gone."));
        ctx.RenderComponent<FocusTrap>(parameters => parameters.AddChildContent("<button>Inside</button>"));

        Assert.That(() => ctx.DisposeComponents(), Throws.Nothing);
    }

    [Test]
    public void FocusTargetIsSent()
    {
        using var ctx = new Bunit.TestContext();
        var module = SetupModule(ctx);
        var target = new ElementReference("target-id");

        ctx.RenderComponent<FocusTrap>(parameters => parameters
            .Add(p => p.FocusTarget, target)
            .AddChildContent("<button>Inside</button>"));

        var activate = module.Invocations["activateFocusTrap"].Single();
        Assert.That(activate.Arguments, Has.Count.EqualTo(3));
        Assert.That(((ElementReference)activate.Arguments[2]!).Id, Is.EqualTo("target-id"));
    }

    [Test]
    public void AFocusTargetNotRenderedYetLeavesTheContainerToTakeFocus()
    {
        using var ctx = new Bunit.TestContext();
        var module = SetupModule(ctx);

        ctx.RenderComponent<FocusTrap>(parameters => parameters
            .Add(p => p.FocusTarget, default(ElementReference))
            .AddChildContent("<button>Inside</button>"));

        Assert.That(module.Invocations["activateFocusTrap"].Single().Arguments[2], Is.Null);
    }

    [Test]
    public async Task KeysPressedInsideDoNotReachHandlersAroundTheTrap()
    {
        using var ctx = new Bunit.TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        var outerKeys = 0;
        var innerKeys = 0;

        var cut = ctx.Render(builder =>
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "onkeydown", EventCallback.Factory.Create<KeyboardEventArgs>(this, () => outerKeys++));
            builder.OpenComponent<FocusTrap>(2);
            builder.AddAttribute(3, nameof(FocusTrap.ChildContent), (RenderFragment)(content =>
            {
                content.OpenElement(0, "input");
                content.AddAttribute(1, "id", "inside");
                content.AddAttribute(2, "onkeydown", EventCallback.Factory.Create<KeyboardEventArgs>(this, () => innerKeys++));
                content.CloseElement();
            }));
            builder.CloseComponent();
            builder.CloseElement();
        });

        await cut.Find("#inside").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });

        Assert.That(innerKeys, Is.EqualTo(1));
        Assert.That(outerKeys, Is.EqualTo(0));
    }

    private static BunitJSModuleInterop SetupModule(Bunit.TestContext ctx)
    {
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        return ctx.JSInterop.SetupModule(Module);
    }
}

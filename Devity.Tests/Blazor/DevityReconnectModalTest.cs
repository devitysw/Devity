namespace Devity.Tests.Blazor;

public class DevityReconnectModalTest
{
    [Test]
    public void RendersTheFrameworksDialog_WithEveryStatesText()
    {
        using var ctx = new Bunit.TestContext();

        var cut = ctx.RenderComponent<DevityReconnectModal>();

        var dialog = cut.Find("dialog#components-reconnect-modal");
        Assert.That(dialog.ClassList, Does.Contain("devity-reconnect"));
        Assert.That(dialog.GetAttribute("data-state"), Is.EqualTo(DevityReconnectState.Connected));
        Assert.That(dialog.GetAttribute("data-quiet-ms"), Is.EqualTo("2000"));
        // It takes focus when it opens and nothing in it can be clicked: no focus ring around it.
        Assert.That(dialog.GetAttribute("style"), Is.EqualTo("outline: none"));
        Assert.That(cut.FindAll("[data-devity-reconnect-for]").Select(e => e.GetAttribute("data-devity-reconnect-for")),
            Is.EquivalentTo(new[] { "reconnecting", "reloading", "paused", "waiting" }));
    }

    [Test]
    public void TheAppsTemplate_ReplacesTheDefaultMarkup()
    {
        using var ctx = new Bunit.TestContext();

        var cut = ctx.RenderComponent<DevityReconnectModal>(p => p
            .Add(x => x.ReconnectingText, "Hold on")
            .Add(x => x.ChildContent, texts => $"<div class='app-box'>{texts.Reconnecting}</div>"));

        Assert.That(cut.Find("dialog .app-box").TextContent, Is.EqualTo("Hold on"));
        Assert.That(cut.FindAll("[data-devity-reconnect-for]"), Is.Empty);
    }
}

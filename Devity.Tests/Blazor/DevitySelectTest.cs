using Microsoft.AspNetCore.Components.Web;

namespace Devity.Tests.Blazor;

public class DevitySelectTest
{
    [Test]
    public void SelectingAnOptionReportsTheValueBeforeTheCloseAnimationEnds()
    {
        using var ctx = new Bunit.TestContext();
        var selected = "one";
        var closed = false;
        var cut = RenderSelect(ctx, value => selected = value, () => closed = true);

        cut.Find("button").Click();
        var click = cut.FindAll("li")[1].ClickAsync(new MouseEventArgs());

        Assert.That(click.IsCompleted, Is.False);
        Assert.That(selected, Is.EqualTo("two"));
        Assert.That(cut.Find(".devity-select").ClassList, Does.Not.Contain("active"));
        Assert.That(cut.Find(".devity-select-value").TextContent, Is.EqualTo("Two"));
        Assert.That(closed, Is.False);
    }

    [Test]
    public async Task SelectingAnOptionInvokesOnClosedAfterTheCloseAnimation()
    {
        using var ctx = new Bunit.TestContext();
        var closedCount = 0;
        var cut = RenderSelect(ctx, _ => { }, () => closedCount++);

        cut.Find("button").Click();
        await cut.FindAll("li")[1].ClickAsync(new MouseEventArgs());

        Assert.That(closedCount, Is.EqualTo(1));
    }

    [Test]
    public async Task ClickingAnOptionsLabelReportsTheValueOnce()
    {
        using var ctx = new Bunit.TestContext();
        var changes = new List<string?>();
        var closedCount = 0;
        var cut = RenderSelect(ctx, changes.Add, () => closedCount++);

        // A browser follows a click on a label with a second click on its input, both bubble up to the option.
        cut.Find("button").Click();
        var first = cut.FindAll("li")[1].ClickAsync(new MouseEventArgs());
        var second = cut.FindAll("li")[1].ClickAsync(new MouseEventArgs());
        await Task.WhenAll(first, second);

        Assert.That(changes, Is.EqualTo(new[] { "two" }));
        Assert.That(closedCount, Is.EqualTo(1));
    }

    [Test]
    public async Task SelectingTheCurrentOptionClosesWithoutReportingAChange()
    {
        using var ctx = new Bunit.TestContext();
        var changes = new List<string?>();
        var closed = false;
        var cut = RenderSelect(ctx, changes.Add, () => closed = true);

        cut.Find("button").Click();
        await cut.FindAll("li")[0].ClickAsync(new MouseEventArgs());

        Assert.That(changes, Is.Empty);
        Assert.That(closed, Is.True);
    }

    [Test]
    public void ToggleDoesNotActAsASubmitButton()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderSelect(ctx, _ => { }, () => { });

        Assert.That(cut.Find(".devity-select-toggle").GetAttribute("type"), Is.EqualTo("button"));
    }

    private static IRenderedComponent<DevitySelect<string>> RenderSelect(
        Bunit.TestContext ctx, Action<string?> onValueChanged, Action onClosed)
    {
        string? value = "one";
        return ctx.RenderComponent<DevitySelect<string>>(parameters => parameters
            .Add(p => p.Items, new Dictionary<string, string?> { ["One"] = "one", ["Two"] = "two" })
            .Add(p => p.Value, value)
            .Add(p => p.ValueChanged, onValueChanged)
            .Add(p => p.ValueExpression, () => value)
            .Add(p => p.OnClosed, onClosed));
    }
}

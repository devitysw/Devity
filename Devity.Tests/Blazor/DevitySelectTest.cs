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

    [Test]
    public void ComboboxAndListboxUseValidRoles()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderSelect(ctx, _ => { }, () => { });

        var toggle = cut.Find(".devity-select-toggle");
        var options = cut.Find(".devity-select-options");

        Assert.That(toggle.GetAttribute("role"), Is.EqualTo("combobox"));
        Assert.That(toggle.GetAttribute("aria-haspopup"), Is.EqualTo("listbox"));
        Assert.That(toggle.GetAttribute("aria-controls"), Is.EqualTo(options.Id));
        Assert.That(options.GetAttribute("role"), Is.EqualTo("listbox"));
        Assert.That(cut.FindAll("li").Select(li => li.GetAttribute("role")), Is.All.EqualTo("option"));
    }

    [Test]
    public async Task AriaExpandedIsAlwaysTrueOrFalse()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderSelect(ctx, _ => { }, () => { });

        Assert.That(cut.Find("button").GetAttribute("aria-expanded"), Is.EqualTo("false"));

        cut.Find("button").Click();
        Assert.That(cut.Find("button").GetAttribute("aria-expanded"), Is.EqualTo("true"));

        await cut.FindAll("li")[1].ClickAsync(new MouseEventArgs());
        Assert.That(cut.Find("button").GetAttribute("aria-expanded"), Is.EqualTo("false"));
    }

    [Test]
    public void AriaLabelNamesTheCombobox()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderSelect(ctx, _ => { }, () => { }, ariaLabel: "Transition");

        var toggle = cut.Find(".devity-select-toggle");

        Assert.That(toggle.GetAttribute("aria-label"), Is.EqualTo("Transition"));
        Assert.That(toggle.HasAttribute("aria-labelledby"), Is.False);
    }

    [Test]
    public void ComboboxHasNoNameAttributesWithoutAriaLabel()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderSelect(ctx, _ => { }, () => { });

        var toggle = cut.Find(".devity-select-toggle");

        Assert.That(toggle.HasAttribute("aria-label"), Is.False);
        Assert.That(toggle.HasAttribute("aria-labelledby"), Is.False);
    }

    [Test]
    public async Task OnlyTheSelectedOptionIsMarkedSelected()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderSelect(ctx, _ => { }, () => { });

        Assert.That(SelectedStates(cut), Is.EqualTo(new[] { "true", null }));

        cut.Find("button").Click();
        await cut.FindAll("li")[1].ClickAsync(new MouseEventArgs());

        Assert.That(SelectedStates(cut), Is.EqualTo(new[] { null, "true" }));
    }

    [Test]
    public void NoOptionIsMarkedSelectedWhenTheValueMatchesNone()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderSelect(ctx, _ => { }, () => { }, value: "three");

        Assert.That(SelectedStates(cut), Is.EqualTo(new string?[] { null, null }));
    }

    [Test]
    public void ShownOptionFollowsAValueChangeFromTheParent()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderSelect(ctx, _ => { }, () => { });

        cut.SetParametersAndRender(parameters => parameters.Add(p => p.Value, "two"));

        Assert.That(cut.Find(".devity-select-value").TextContent, Is.EqualTo("Two"));
        Assert.That(SelectedStates(cut), Is.EqualTo(new[] { null, "true" }));

        cut.SetParametersAndRender(parameters => parameters.Add(p => p.Value, null));

        Assert.That(cut.Find(".devity-select-value").TextContent, Is.EqualTo(" "));
        Assert.That(SelectedStates(cut), Is.EqualTo(new string?[] { null, null }));
    }

    [Test]
    public void ShownOptionFollowsNewItems()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderSelect(ctx, _ => { }, () => { });

        cut.SetParametersAndRender(parameters => parameters
            .Add(p => p.Items, new Dictionary<string, string?> { ["First"] = "one", ["Second"] = "two" }));

        Assert.That(cut.Find(".devity-select-value").TextContent, Is.EqualTo("First"));
    }

    [Test]
    public async Task PickedOptionStaysShownWhenAnotherOptionHasTheSameValue()
    {
        using var ctx = new Bunit.TestContext();
        var cut = RenderSelect(ctx, _ => { }, () => { },
            items: new Dictionary<string, string?> { ["One"] = "one", ["Uno"] = "one" });

        cut.Find("button").Click();
        await cut.FindAll("li")[1].ClickAsync(new MouseEventArgs());
        cut.SetParametersAndRender(parameters => parameters.Add(p => p.Value, "one"));

        Assert.That(cut.Find(".devity-select-value").TextContent, Is.EqualTo("Uno"));
    }

    [Test]
    public async Task ConvertMethodIsAppliedToThePickedValue()
    {
        using var ctx = new Bunit.TestContext();
        var changes = new List<string?>();
        var cut = RenderSelect(ctx, changes.Add, () => { }, value: "ONE", convert: v => v?.ToUpperInvariant());

        Assert.That(cut.Find(".devity-select-value").TextContent, Is.EqualTo("One"));

        cut.Find("button").Click();
        await cut.FindAll("li")[1].ClickAsync(new MouseEventArgs());
        cut.SetParametersAndRender(parameters => parameters.Add(p => p.Value, "TWO"));

        Assert.That(changes, Is.EqualTo(new[] { "TWO" }));
        Assert.That(cut.Find(".devity-select-value").TextContent, Is.EqualTo("Two"));
    }

    private static string?[] SelectedStates(IRenderedComponent<DevitySelect<string>> cut) =>
        cut.FindAll("li").Select(li => li.GetAttribute("aria-selected")).ToArray();

    private static IRenderedComponent<DevitySelect<string>> RenderSelect(
        Bunit.TestContext ctx, Action<string?> onValueChanged, Action onClosed,
        string? value = "one", string? ariaLabel = null,
        Dictionary<string, string?>? items = null, Func<string?, string?>? convert = null)
    {
        return ctx.RenderComponent<DevitySelect<string>>(parameters => parameters
            .Add(p => p.Items, items ?? new Dictionary<string, string?> { ["One"] = "one", ["Two"] = "two" })
            .Add(p => p.Value, value)
            .Add(p => p.ValueChanged, onValueChanged)
            .Add(p => p.ValueExpression, () => value)
            .Add(p => p.OnClosed, onClosed)
            .Add(p => p.AriaLabel, ariaLabel)
            .Add(p => p.ConvertMethod, convert));
    }
}

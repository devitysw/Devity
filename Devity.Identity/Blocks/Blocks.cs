using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace Devity.Identity.Blocks;

// The blocks the account pages are made of. An app inherits one, draws it in its own style and registers it with
// DevityIdentityOptions.Draw<TBlock, TComponent>(). New parameters may be added; removing or renaming one breaks apps.

/// <summary>A signed-out page: login, registration, forgotten password and the messages around them.</summary>
public abstract class AccountFrame : ComponentBase
{
    [Parameter] public AccountPage Page { get; set; }
    [Parameter] public string Title { get; set; } = "";
    [Parameter] public string? Description { get; set; }

    /// <summary>The result of the last action, or nothing. Draw it above <see cref="ChildContent"/>.</summary>
    [Parameter] public RenderFragment? Status { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>The buttons of the external logins; null when the app has none.</summary>
    [Parameter] public RenderFragment? ExternalLogins { get; set; }

    [Parameter] public IReadOnlyList<AccountLink> Links { get; set; } = [];
}

/// <summary>A card, or a heading with content, on a page under <c>/Account/Manage</c>. A page can have several.</summary>
public abstract class AccountSection : ComponentBase
{
    [Parameter] public AccountPage Page { get; set; }
    [Parameter] public string Title { get; set; } = "";
    [Parameter] public string? Description { get; set; }
    [Parameter] public RenderFragment? Status { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
}

/// <summary>A text field with its label and error. Use <see cref="Input"/> and <see cref="Error"/> for the working parts.</summary>
public abstract class AccountField : ComponentBase
{
    /// <summary>The input's id and form field name.</summary>
    [Parameter] public string Id { get; set; } = "";
    [Parameter] public string Label { get; set; } = "";
    [Parameter] public string Type { get; set; } = "text";
    [Parameter] public string? Placeholder { get; set; }
    [Parameter] public string? Hint { get; set; }
    [Parameter] public string? Autocomplete { get; set; }
    [Parameter] public bool Required { get; set; } = true;

    /// <summary>The field only shows a value.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>The value is a confirmed e-mail address.</summary>
    [Parameter] public bool Verified { get; set; }

    /// <summary>"Forgot your password?" on the login page's password; also among the frame's links.</summary>
    [Parameter] public AccountLink? Link { get; set; }

    [Parameter] public string? Value { get; set; }
    [Parameter] public EventCallback<string?> ValueChanged { get; set; }
    [Parameter] public Expression<Func<string?>>? ValueExpression { get; set; }

    protected RenderFragment Input(string? css = null) => builder =>
    {
        if (Disabled || ValueExpression is null)
        {
            builder.OpenElement(0, "input");
            builder.AddAttribute(1, "type", Type);
            builder.AddAttribute(2, "id", Id);
            builder.AddAttribute(3, "class", css);
            builder.AddAttribute(4, "value", Value);
            builder.AddAttribute(5, "disabled", true);
            builder.CloseElement();
            return;
        }

        builder.OpenComponent<InputText>(10);
        builder.AddComponentParameter(11, nameof(InputText.Value), Value);
        builder.AddComponentParameter(12, nameof(InputText.ValueChanged), ValueChanged);
        builder.AddComponentParameter(13, nameof(InputText.ValueExpression), ValueExpression);
        builder.AddComponentParameter(14, "id", Id);
        // Named explicitly: the name that Blazor works out from the expression would change with a generic input type.
        builder.AddComponentParameter(15, "name", Id);
        builder.AddComponentParameter(16, "type", Type);
        if (css is not null)
            builder.AddComponentParameter(17, "class", css);
        if (Autocomplete is not null)
            builder.AddComponentParameter(18, "autocomplete", Autocomplete);
        if (Placeholder is not null)
            builder.AddComponentParameter(19, "placeholder", Placeholder);
        if (Required)
            builder.AddComponentParameter(20, "aria-required", "true");
        builder.CloseComponent();
    };

    protected RenderFragment Error(string? css = null) => builder =>
    {
        if (Disabled || ValueExpression is null)
            return;

        builder.OpenComponent<ValidationMessage<string?>>(0);
        builder.AddComponentParameter(1, "For", ValueExpression);
        if (css is not null)
            builder.AddComponentParameter(2, "class", css);
        builder.CloseComponent();
    };
}

public abstract class AccountCheckbox : ComponentBase
{
    [Parameter] public string Id { get; set; } = "";
    [Parameter] public string Label { get; set; } = "";

    /// <summary>A label with markup, such as links to the terms; null when <see cref="Label"/> is all there is.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    [Parameter] public bool Value { get; set; }
    [Parameter] public EventCallback<bool> ValueChanged { get; set; }
    [Parameter] public Expression<Func<bool>>? ValueExpression { get; set; }

    protected RenderFragment Input(string? css = null) => builder =>
    {
        builder.OpenComponent<InputCheckbox>(0);
        builder.AddComponentParameter(1, nameof(InputCheckbox.Value), Value);
        builder.AddComponentParameter(2, nameof(InputCheckbox.ValueChanged), ValueChanged);
        builder.AddComponentParameter(3, nameof(InputCheckbox.ValueExpression), ValueExpression);
        builder.AddComponentParameter(4, "id", Id);
        builder.AddComponentParameter(5, "name", Id);
        if (css is not null)
            builder.AddComponentParameter(6, "class", css);
        builder.CloseComponent();
    };

    protected RenderFragment Error(string? css = null) => builder =>
    {
        if (ValueExpression is null)
            return;

        builder.OpenComponent<ValidationMessage<bool>>(0);
        builder.AddComponentParameter(1, "For", ValueExpression);
        if (css is not null)
            builder.AddComponentParameter(2, "class", css);
        builder.CloseComponent();
    };
}

/// <summary>A button, or a link that looks like one. <see cref="Element"/> renders the right one of the two.</summary>
public abstract class AccountButton : ComponentBase
{
    [Parameter] public AccountPage Page { get; set; }
    [Parameter] public AccountButtonKind Kind { get; set; }
    [Parameter] public string Text { get; set; } = "";

    /// <summary>Set when it is a link.</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>The button is one of several in an <see cref="AccountItem"/>.</summary>
    [Parameter] public bool Small { get; set; }

    [Parameter] public string? Name { get; set; }
    [Parameter] public string? Value { get; set; }

    /// <summary>The id of the form it submits, when it is outside of it.</summary>
    [Parameter] public string? Form { get; set; }

    /// <param name="css">The class of the element.</param>
    /// <param name="content">What is in it; <see cref="Text"/> when null.</param>
    protected RenderFragment Element(string? css = null, RenderFragment? content = null) => builder =>
    {
        if (Href is not null)
        {
            builder.OpenElement(0, "a");
            builder.AddAttribute(1, "href", Href);
        }
        else
        {
            builder.OpenElement(10, "button");
            builder.AddAttribute(11, "type", "submit");
            builder.AddAttribute(12, "name", Name);
            builder.AddAttribute(13, "value", Value);
            builder.AddAttribute(14, "form", Form);
        }

        builder.AddAttribute(20, "class", css);
        if (content is not null)
            builder.AddContent(21, content);
        else
            builder.AddContent(22, Text);
        builder.CloseElement();
    };
}

/// <summary>The result of the last action.</summary>
public abstract class AccountStatus : ComponentBase
{
    [Parameter] public string Text { get; set; } = "";
    [Parameter] public bool IsError { get; set; }
}

/// <summary>Something to know before going on.</summary>
public abstract class AccountNotice : ComponentBase
{
    [Parameter] public AccountNoticeKind Kind { get; set; }
    [Parameter] public string? Title { get; set; }
    [Parameter] public RenderFragment? ChildContent { get; set; }
}

/// <summary>One of several things with its buttons: a passkey, an external login, a step of two-factor authentication.</summary>
public abstract class AccountItem : ComponentBase
{
    [Parameter] public AccountPage Page { get; set; }
    [Parameter] public string Title { get; set; } = "";
    [Parameter] public string? Description { get; set; }

    /// <summary>Whether it is set up; null when that doesn't apply.</summary>
    [Parameter] public bool? Good { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }
}

public abstract class AccountRecoveryCodes : ComponentBase
{
    [Parameter] public IReadOnlyList<string> Codes { get; set; } = [];
}

/// <summary>The key to add to an authenticator app, as a QR code and as text.</summary>
public abstract class AccountAuthenticatorKey : ComponentBase
{
    /// <summary>The QR code as an SVG that scales to the size of its container.</summary>
    [Parameter] public MarkupString QrCode { get; set; }

    /// <summary>What the QR code is, for screen readers.</summary>
    [Parameter] public string QrCodeLabel { get; set; } = "";

    /// <summary>The key in groups of four letters.</summary>
    [Parameter] public string Key { get; set; } = "";
}

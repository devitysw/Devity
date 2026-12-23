using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace Devity.Identity.Shared;

/// <summary>
/// Checks a form's data annotations like <c>DataAnnotationsValidator</c>, with the messages in the language of the
/// account pages.
/// </summary>
public sealed class AccountValidation : ComponentBase, IDisposable
{
    private ValidationMessageStore? _messages;
    private EditContext? _form;

    [Inject] private AccountTexts Texts { get; set; } = default!;

    [CascadingParameter] private EditContext Form { get; set; } = default!;

    /// <summary>Fields that this form doesn't ask for.</summary>
    [Parameter] public IReadOnlyCollection<string> Skip { get; set; } = [];

    protected override void OnInitialized()
    {
        _form = Form;
        _messages = new ValidationMessageStore(_form);
        _form.OnValidationRequested += Validate;
    }

    private void Validate(object? sender, ValidationRequestedEventArgs args)
    {
        var model = _form!.Model;
        _messages!.Clear();

        foreach (var property in model.GetType().GetProperties().Where(property => !Skip.Contains(property.Name)))
        {
            var name = Texts[property.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? property.Name];
            var context = new ValidationContext(model) { MemberName = property.Name, DisplayName = name };
            var value = property.GetValue(model);

            foreach (var attribute in property.GetCustomAttributes<ValidationAttribute>().OrderByDescending(a => a is RequiredAttribute))
            {
                if (attribute.GetValidationResult(value, context) == ValidationResult.Success)
                    continue;

                _messages.Add(_form.Field(property.Name), Message(attribute, name));
                break;
            }
        }

        if (model is IValidatableObject validatable)
        {
            foreach (var result in validatable.Validate(new ValidationContext(model)).Where(result => result != ValidationResult.Success))
                foreach (var member in result.MemberNames.DefaultIfEmpty(""))
                    _messages.Add(_form.Field(member), Texts[result.ErrorMessage ?? ""]);
        }

        _form.NotifyValidationStateChanged();
    }

    private string Message(ValidationAttribute attribute, string name)
    {
        var template = attribute switch
        {
            { ErrorMessageResourceName: not null } => null,
            RequiredAttribute { ErrorMessage: null } => "The {0} field is required.",
            _ => attribute.ErrorMessage,
        };

        if (template is null)
            return attribute.FormatErrorMessage(name);

        return attribute is StringLengthAttribute length
            ? string.Format(CultureInfo.CurrentCulture, Texts[template], name, length.MaximumLength, length.MinimumLength)
            : string.Format(CultureInfo.CurrentCulture, Texts[template], name);
    }

    public void Dispose() => _form?.OnValidationRequested -= Validate;
}

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;

namespace Devity.Identity;

/// <summary>What a new user fills in. Inherit it to ask for more; see <see cref="DevityIdentityOptions.RegisterWith{TInput, TFields}"/>.</summary>
public class RegisterInput
{
    [Required, EmailAddress, Display(Name = "Email")]
    public string Email { get; set; } = "";

    /// <summary>Not asked for, and not checked, after an external login.</summary>
    [Required, DataType(DataType.Password), Display(Name = "Password")]
    public string Password { get; set; } = "";

    [DataType(DataType.Password), Display(Name = "Confirm password")]
    [Compare(nameof(Password), ErrorMessage = "The passwords do not match.")]
    public string ConfirmPassword { get; set; } = "";
}

/// <summary>
/// The app's own registration fields. Bind to <c>Input</c> under that name, because the form's field names come from it:
/// <c>&lt;FieldSlot Id="Input.FullName" Label="Full name" @bind-Value="Input.FullName" /&gt;</c>.
/// </summary>
public abstract class RegisterFields<TInput> : ComponentBase
    where TInput : RegisterInput
{
    [Parameter, EditorRequired]
    public TInput Input { get; set; } = default!;
}

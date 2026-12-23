using System.ComponentModel.DataAnnotations;

namespace Devity.Identity;

/// <summary>What a new user fills in. Inherit it to ask for more; the app's register and external login pages name the type: <c>@inherits RegisterPage&lt;ApplicationUser, MyInput&gt;</c>.</summary>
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

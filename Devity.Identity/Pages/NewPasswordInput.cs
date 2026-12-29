using System.ComponentModel.DataAnnotations;

namespace Devity.Identity.Pages;

public class NewPasswordInput
{
    [Required, DataType(DataType.Password), Display(Name = "New password")]
    public string NewPassword { get; set; } = "";

    [DataType(DataType.Password), Display(Name = "Confirm password")]
    [Compare(nameof(NewPassword), ErrorMessage = "The passwords do not match.")]
    public string ConfirmPassword { get; set; } = "";
}

using System.ComponentModel.DataAnnotations;

namespace Devity.Identity.Pages;

public class EmailInput
{
    [Required, EmailAddress, Display(Name = "Email")]
    public string Email { get; set; } = "";
}

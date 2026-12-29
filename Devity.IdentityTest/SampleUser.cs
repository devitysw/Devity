using Devity.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace Devity.IdentityTest;

/// <summary>A user class with its own key type and a required property, the hardest case for the package.</summary>
public class SampleUser : IdentityUser<int>
{
    [PersonalData]
    public required string FullName { get; set; }
}

public class SampleContext(DbContextOptions<SampleContext> options)
    : IdentityDbContext<SampleUser, IdentityRole<int>, int>(options);

public class SampleRegisterInput : RegisterInput
{
    [Required, Display(Name = "Full name")]
    public string FullName { get; set; } = "";

    [Range(typeof(bool), "true", "true", ErrorMessage = "Please accept the terms.")]
    public bool AcceptTerms { get; set; }
}

public class SampleAccountEvents : AccountEvents<SampleUser>
{
    public override Task<string?> RefuseAsync(NewAccount<SampleUser> account) => Task.FromResult(
        account.Input.Email.EndsWith("@refused.test", StringComparison.OrdinalIgnoreCase) ? "This address can't register." : null);

    public override Task CreatingAsync(NewAccount<SampleUser> account)
    {
        account.User.FullName = ((SampleRegisterInput)account.Input).FullName;
        return Task.CompletedTask;
    }
}

namespace Devity.Identity.Shared;

/// <summary>The browser's answer to a passkey prompt.</summary>
public class PasskeyInput
{
    public string? CredentialJson { get; set; }
    public string? Error { get; set; }
}

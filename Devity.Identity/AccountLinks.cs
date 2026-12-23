using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.WebUtilities;

namespace Devity.Identity;

/// <summary>Full addresses for e-mails.</summary>
public sealed class AccountLinks(NavigationManager navigation, DevityIdentityOptions options)
{
    public string Build(string path, Dictionary<string, string?> query)
    {
        var origin = string.IsNullOrWhiteSpace(options.PublicOrigin) ? navigation.BaseUri : options.PublicOrigin;
        return QueryHelpers.AddQueryString(
            $"{origin.TrimEnd('/')}/{path}", query.Where(pair => !string.IsNullOrEmpty(pair.Value)));
    }

    /// <summary>Identity's tokens in the form they have in a link.</summary>
    internal static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    /// <summary>The token from a link, or null when the link was damaged.</summary>
    internal static string? Decode(string? code)
    {
        try
        {
            return code is null ? null : Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}

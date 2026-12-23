using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Http;

namespace Devity.Identity;

/// <summary>Redirects within the app, optionally with a message the next page shows. Never leaves the app's own address.</summary>
public sealed class AccountRedirects(NavigationManager navigation)
{
    // The name and the prefix are those of the ASP.NET Core template: during a blue/green deploy one copy of the app
    // writes the cookie and the other one may read it.
    internal const string StatusCookieName = "Identity.StatusMessage";
    internal const string ErrorPrefix = "Error: ";

    private static readonly CookieBuilder StatusCookie = new()
    {
        SameSite = SameSiteMode.Strict,
        HttpOnly = true,
        IsEssential = true,
        MaxAge = TimeSpan.FromSeconds(5),
    };

    /// <summary>Goes to a page of the app. Anything else, such as another site, becomes the home page.</summary>
    public void To(string? uri) => navigation.NavigateTo(Local(uri));

    public void To(string uri, Dictionary<string, object?> query) => To(navigation.GetUriWithQueryParameters(uri, query));

    public void ToWithStatus(string uri, string message, HttpContext context, bool isError = false)
    {
        context.Response.Cookies.Append(StatusCookieName, isError ? ErrorPrefix + message : message, StatusCookie.Build(context));
        To(uri);
    }

    public void ToCurrentPageWithStatus(string message, HttpContext context, bool isError = false) =>
        ToWithStatus(navigation.ToAbsoluteUri(navigation.Uri).GetLeftPart(UriPartial.Path), message, context, isError);

    internal string Local(string? uri)
    {
        if (string.IsNullOrEmpty(uri))
            return "";

        if (uri.StartsWith(navigation.BaseUri, StringComparison.OrdinalIgnoreCase))
            uri = navigation.ToBaseRelativePath(uri);
        else if (!Uri.IsWellFormedUriString(uri, UriKind.Relative))
            return "";

        // "//host" and "/\host" are relative URIs that browsers take to another site.
        return uri.StartsWith("//", StringComparison.Ordinal) || uri.Contains('\\') ? "" : uri;
    }
}

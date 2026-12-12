namespace Devity.Blazor;

/// <summary>What <see cref="DevityErrorBoundary"/> gives its <c>ErrorTemplate</c>.</summary>
/// <param name="ErrorId">A short id, also in the log entry, so a user's report can be matched to it.</param>
/// <param name="Recover">For the app's "Try again" button.</param>
/// <param name="Exception">The exception, in Development only; null otherwise.</param>
/// <param name="Message">The default text in the current UI culture.</param>
/// <param name="TryAgainText">The default button text in the current UI culture.</param>
public sealed record DevityError(
    string ErrorId,
    Action Recover,
    Exception? Exception,
    string Message,
    string TryAgainText);

/// <summary>What <see cref="DevityErrorInfo"/> gives the app's error page.</summary>
/// <param name="RequestId">The request's trace id, to match a report to the log.</param>
/// <param name="IsDevelopment">Show details only when true.</param>
/// <param name="Title">The default title in the current UI culture.</param>
/// <param name="Message">The default text in the current UI culture.</param>
public sealed record DevityErrorPageInfo(
    string? RequestId,
    bool IsDevelopment,
    string Title,
    string Message);

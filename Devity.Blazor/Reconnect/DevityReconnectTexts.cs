namespace Devity.Blazor;

/// <summary>The texts <see cref="DevityReconnectModal"/> offers its template, one per state, in the current UI
/// culture (Slovak and English built in).</summary>
public sealed record DevityReconnectTexts(
    string Reconnecting,
    string Reloading,
    string Paused,
    string WaitingForServer);

/// <summary>The states <see cref="DevityReconnectModal"/> puts in the dialog's <c>data-state</c> attribute. The
/// circuit is gone while they apply, so they are set by script, not by rendering: style on
/// <c>[data-state="…"]</c>, or mark elements with <c>data-devity-reconnect-for="reconnecting reloading"</c> and
/// the script hides the others.</summary>
public static class DevityReconnectState
{
    /// <summary>Connected; the dialog is closed.</summary>
    public const string Connected = "connected";

    /// <summary>The connection dropped less than <see cref="DevityReconnectModal.QuietMilliseconds"/> ago: still
    /// closed, since most deploy reconnects finish in that time.</summary>
    public const string Quiet = "quiet";

    /// <summary>Reconnecting, shown.</summary>
    public const string Reconnecting = "reconnecting";

    /// <summary>The server no longer has the circuit: resuming it, else reloading the page.</summary>
    public const string Reloading = "reloading";

    /// <summary>The circuit is paused; it resumes when the page is visible.</summary>
    public const string Paused = "paused";

    /// <summary>The server does not answer: polling it until it is back, without giving up.</summary>
    public const string WaitingForServer = "waiting";
}

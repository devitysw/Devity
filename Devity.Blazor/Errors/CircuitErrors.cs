using Microsoft.JSInterop;

namespace Devity.Blazor;

/// <summary>Exceptions that only mean the browser went away (tab closed, connection dropped, a deploy moved the
/// circuit), not a bug. Not worth logging as errors or reporting to Nexlo.</summary>
public static class CircuitErrors
{
    private const string EndInvokeDotNetFrame =
        "Microsoft.AspNetCore.Components.Server.Circuits.RemoteJSRuntime.EndInvokeDotNet(";

    public static bool IsCircuitClosed(Exception? exception)
    {
        switch (exception)
        {
            case null:
                return false;
            case JSDisconnectedException:
                return true;
            case AggregateException aggregate:
                return aggregate.InnerExceptions.Count > 0 && aggregate.InnerExceptions.All(IsCircuitClosed);
            case ObjectDisposedException disposed:
                return (disposed.ObjectName ?? string.Empty).Contains("Circuit", StringComparison.OrdinalIgnoreCase)
                    || (disposed.ObjectName ?? string.Empty).Contains("JSRuntime", StringComparison.OrdinalIgnoreCase)
                    || disposed.Message.Contains("circuit", StringComparison.OrdinalIgnoreCase);
            case NullReferenceException when exception.StackTrace?.Contains(EndInvokeDotNetFrame, StringComparison.Ordinal) == true:
                // A late JS reply to a circuit that is already gone (see Nexlo bb1ab17).
                return true;
            case JSException js when js.Message.Contains("disconnected", StringComparison.OrdinalIgnoreCase):
                return true;
            default:
                return exception.InnerException is not null && IsCircuitClosed(exception.InnerException);
        }
    }
}

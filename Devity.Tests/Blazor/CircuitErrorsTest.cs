using Microsoft.JSInterop;

namespace Devity.Tests.Blazor;

public class CircuitErrorsTest
{
    [Test]
    public void ClosedCircuitExceptions_AreRecognised()
    {
        Assert.That(CircuitErrors.IsCircuitClosed(new JSDisconnectedException("gone")), Is.True);
        Assert.That(CircuitErrors.IsCircuitClosed(new AggregateException(new JSDisconnectedException("gone"))), Is.True);
        Assert.That(CircuitErrors.IsCircuitClosed(new InvalidOperationException("wrap", new JSDisconnectedException("gone"))), Is.True);
        Assert.That(CircuitErrors.IsCircuitClosed(new ObjectDisposedException("CircuitHost")), Is.True);
    }

    [Test]
    public void RealErrors_AreNot()
    {
        Assert.That(CircuitErrors.IsCircuitClosed(null), Is.False);
        Assert.That(CircuitErrors.IsCircuitClosed(new InvalidOperationException("bug")), Is.False);
        Assert.That(CircuitErrors.IsCircuitClosed(new ObjectDisposedException("DbContext")), Is.False);
        Assert.That(CircuitErrors.IsCircuitClosed(new NullReferenceException()), Is.False);
        Assert.That(CircuitErrors.IsCircuitClosed(new AggregateException(new JSDisconnectedException("gone"), new InvalidOperationException("bug"))), Is.False);
    }
}

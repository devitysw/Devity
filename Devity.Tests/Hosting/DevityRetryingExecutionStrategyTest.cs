using System.Data.Common;
using System.Net.Sockets;
using Devity.Hosting;

namespace Devity.Tests.Hosting;

public class DevityRetryingExecutionStrategyTest
{
    private sealed class TestDbException(bool transient, Exception? inner = null) : DbException("test", inner)
    {
        public override bool IsTransient => transient;
    }

    private static IEnumerable<TestCaseData> Retried()
    {
        yield return new TestCaseData(new TestDbException(transient: true)).SetName("A transient provider error");
        yield return new TestCaseData(new TimeoutException()).SetName("A timeout");
        yield return new TestCaseData(new IOException("Unable to write data to the transport connection", new SocketException(10054)))
            .SetName("A connection lost while writing");
        yield return new TestCaseData(new TestDbException(transient: false, new IOException("Failed to read the result set")))
            .SetName("A connection lost while reading, inside the provider's exception");
        yield return new TestCaseData(new EndOfStreamException()).SetName("A connection closed by the server");
        yield return new TestCaseData(new InvalidOperationException("wrapped", new SocketException(10061)))
            .SetName("A socket error further down");
    }

    private static IEnumerable<TestCaseData> NotRetried()
    {
        yield return new TestCaseData(new TestDbException(transient: false)).SetName("A permanent provider error (e.g. a duplicate key)");
        yield return new TestCaseData(new InvalidOperationException("bug")).SetName("An error in the app");
        yield return new TestCaseData(new ArgumentException("bug")).SetName("An argument error");
    }

    [TestCaseSource(nameof(Retried))]
    public void Retries(Exception exception)
        => Assert.That(DevityRetryingExecutionStrategy.IsRetryable(exception), Is.True);

    [TestCaseSource(nameof(NotRetried))]
    public void DoesNotRetry(Exception exception)
        => Assert.That(DevityRetryingExecutionStrategy.IsRetryable(exception), Is.False);
}

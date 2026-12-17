using System.Data.Common;
using System.Net.Sockets;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace Devity.Hosting;

/// <summary>
/// EF Core's retrying execution strategy for any relational provider. It retries what the provider marks as transient
/// (<see cref="DbException.IsTransient"/>, e.g. "Unable to connect to any of the specified MySQL hosts" while MySQL
/// restarts) and timeouts, like the providers' own <c>EnableRetryOnFailure()</c>. It also retries a connection lost
/// while in use: when MySQL stops in the middle of a request, or the app picks a connection the server has already
/// closed, the driver throws an <see cref="IOException"/> or <see cref="SocketException"/> (as such, or inside a
/// <see cref="DbException"/>) that the providers do not count as transient, so the request failed even with
/// <c>EnableRetryOnFailure()</c>. The server rolls back what the lost connection had not committed, so the operation
/// runs again from the start.
/// </summary>
public class DevityRetryingExecutionStrategy(ExecutionStrategyDependencies dependencies)
    : ExecutionStrategy(dependencies, DefaultMaxRetryCount, DefaultMaxDelay)
{
    protected override bool ShouldRetryOn(Exception exception) => IsRetryable(exception);

    internal static bool IsRetryable(Exception exception)
    {
        for (var e = exception; e is not null; e = e.InnerException)
        {
            if (e is DbException { IsTransient: true } or TimeoutException or IOException or SocketException)
            {
                return true;
            }
        }

        return false;
    }
}

public static class DevityRetryingExecutionStrategyExtensions
{
    /// <summary>
    /// Retries failed database operations with <see cref="DevityRetryingExecutionStrategy"/>: up to 6 times, waiting
    /// up to 30 seconds in all, like <c>EnableRetryOnFailure()</c>, which it replaces:
    /// <c>options.UseMySql(connectionString, serverVersion, mysql => mysql.EnableDevityRetryOnFailure())</c>.
    /// A transaction the app opens itself must then run through
    /// <c>db.Database.CreateExecutionStrategy().ExecuteAsync(…)</c>, with a new DbContext for each attempt.
    /// </summary>
    public static TBuilder EnableDevityRetryOnFailure<TBuilder, TExtension>(
        this RelationalDbContextOptionsBuilder<TBuilder, TExtension> builder)
        where TBuilder : RelationalDbContextOptionsBuilder<TBuilder, TExtension>
        where TExtension : RelationalOptionsExtension, new()
        => builder.ExecutionStrategy(dependencies => new DevityRetryingExecutionStrategy(dependencies));
}

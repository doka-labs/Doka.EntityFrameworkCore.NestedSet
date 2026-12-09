extern alias UserGroupsSample;
using Microsoft.EntityFrameworkCore.Storage;
using SampleReadSnapshot = UserGroupsSample::Doka.EntityFrameworkCore.NestedSet.Samples.SampleReadSnapshot;

namespace Doka.EntityFrameworkCore.NestedSet.Tests.Samples;

public sealed partial class SampleReadSnapshotTests
{
    /// <summary>
    /// A successful read inside the caller transaction sees its writes and leaves the transaction to the caller.
    /// </summary>
    /// <returns>A task completing after transaction ownership has been checked.</returns>
    [Fact]
    public async Task RunAsync_SuccessfulReadInCallerTransaction_RemainsOwnedByCaller()
    {
        // Arrange
        await using var directory = new SampleLifecycleDirectory();
        var observer = new SnapshotTransactionObserver();
        await using var context = ObservedContext(directory, observer);
        await using var caller = await ArrangeCallerTransactionAsync(context, observer);
        using var stop = new CancellationTokenSource();
        var reads = 0;
        string? valueRead = null;
        var readToken = CancellationToken.None;

        // Act
        var result = await SampleReadSnapshot.RunAsync(
            context,
            async callbackCancellationToken =>
            {
                readToken = callbackCancellationToken;
                valueRead = await context
                    .Sentinels
                    .AsNoTracking()
                    .Select(row => row.Value)
                    .SingleAsync(callbackCancellationToken);

                reads++;

                return valueRead;
            },
            stop.Token);

        // Assert
        Assert.Equal("caller-change", result);
        Assert.Equal(1, reads);
        Assert.Equal("caller-change", valueRead);
        Assert.Equal(stop.Token, readToken);
        AssertCallerTransactionRetained(context, caller, observer);
    }

    /// <summary>
    /// A failing read inside the caller transaction surfaces its failure and leaves the transaction to the caller.
    /// </summary>
    /// <returns>A task completing after transaction ownership has been checked.</returns>
    [Fact]
    public async Task RunAsync_FailedReadInCallerTransaction_RemainsOwnedByCaller()
    {
        // Arrange
        await using var directory = new SampleLifecycleDirectory();
        var observer = new SnapshotTransactionObserver();
        await using var context = ObservedContext(directory, observer);
        await using var caller = await ArrangeCallerTransactionAsync(context, observer);
        using var stop = new CancellationTokenSource();
        var reads = 0;
        string? valueRead = null;
        var readToken = CancellationToken.None;
        var failure = new SnapshotReadException();

        // Act
        var error = await Record.ExceptionAsync(() => SampleReadSnapshot.RunAsync<string>(
            context,
            async callbackCancellationToken =>
            {
                readToken = callbackCancellationToken;

                // WHY: SampleReadSnapshot.RunAsync awaits this read before its task completes, and
                // Record.ExceptionAsync awaits that task before the context is disposed.
                // ReSharper disable once AccessToDisposedClosure
                valueRead = await context
                    .Sentinels
                    .AsNoTracking()
                    .Select(row => row.Value)
                    .SingleAsync(callbackCancellationToken);

                reads++;

                throw failure;
            },
            stop.Token));

        // Assert
        Assert.Same(failure, error);
        Assert.Equal(1, reads);
        Assert.Equal("caller-change", valueRead);
        Assert.Equal(stop.Token, readToken);
        AssertCallerTransactionRetained(context, caller, observer);
    }

    /// <summary>
    /// A canceled read inside the caller transaction surfaces its cancellation and leaves the transaction to the
    /// caller.
    /// </summary>
    /// <returns>A task completing after transaction ownership has been checked.</returns>
    [Fact]
    public async Task RunAsync_CanceledReadInCallerTransaction_RemainsOwnedByCaller()
    {
        // Arrange
        await using var directory = new SampleLifecycleDirectory();
        var observer = new SnapshotTransactionObserver();
        await using var context = ObservedContext(directory, observer);
        await using var caller = await ArrangeCallerTransactionAsync(context, observer);
        using var stop = new CancellationTokenSource();
        var reads = 0;
        string? valueRead = null;
        var readToken = CancellationToken.None;

        // Act
        var error = await Record.ExceptionAsync(() => SampleReadSnapshot.RunAsync(
            context,
            async callbackCancellationToken =>
            {
                readToken = callbackCancellationToken;

                // WHY: SampleReadSnapshot.RunAsync awaits this read before its task completes, and
                // Record.ExceptionAsync awaits that task before the context is disposed.
                // ReSharper disable once AccessToDisposedClosure
                valueRead = await context
                    .Sentinels
                    .AsNoTracking()
                    .Select(row => row.Value)
                    .SingleAsync(callbackCancellationToken);

                reads++;

                // WHY: SampleReadSnapshot.RunAsync awaits this read before its task completes, and
                // Record.ExceptionAsync awaits that task before the token source is disposed.
                // ReSharper disable once AccessToDisposedClosure
                await stop.CancelAsync();
                callbackCancellationToken.ThrowIfCancellationRequested();

                return valueRead;
            },
            stop.Token));

        // Assert
        Assert.Equal(
            stop.Token,
            Assert.IsAssignableFrom<OperationCanceledException>(error)
                .CancellationToken);

        Assert.Equal(1, reads);
        Assert.Equal("caller-change", valueRead);
        Assert.Equal(stop.Token, readToken);
        AssertCallerTransactionRetained(context, caller, observer);
    }

    /// <summary>Seeds the sentinel and starts a caller transaction that already changed it.</summary>
    /// <param name="context">The observed context of the caller.</param>
    /// <param name="observer">The transaction observer reset after the caller's own work.</param>
    /// <returns>The caller-owned Serializable transaction.</returns>
    private static async Task<IDbContextTransaction> ArrangeCallerTransactionAsync(
        SampleLifecycleContext context,
        SnapshotTransactionObserver observer
    )
    {
        await SampleLifecycleDirectory.SeedAsync(context, "persisted", CancellationToken.None);
        var caller = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, CancellationToken.None);

        await context.Database.ExecuteSqlRawAsync(
            "UPDATE SampleSentinels SET Value = 'caller-change' WHERE Id = 1",
            CancellationToken.None);

        observer.Reset();

        return caller;
    }

    /// <summary>
    /// Asserts that the snapshot neither started, attached nor committed and the caller's work remains.
    /// </summary>
    /// <param name="context">The observed context of the caller.</param>
    /// <param name="caller">The caller-owned transaction.</param>
    /// <param name="observer">The transaction observer.</param>
    private static void AssertCallerTransactionRetained(
        SampleLifecycleContext context,
        IDbContextTransaction caller,

        // WHY: This Assert helper reads the parameter only inside assertions, which is its whole purpose.
        // ReSharper disable once ParameterOnlyUsedForPreconditionCheck.Local
        SnapshotTransactionObserver observer
    )
    {
        Assert.Equal(0, observer.Started);
        Assert.Equal(0, observer.Attached);
        Assert.Equal(0, observer.Committed);
        Assert.Same(caller, context.Database.CurrentTransaction);
        Assert.Same(
            context.Database.GetDbConnection(),
            caller.GetDbTransaction()
                .Connection);

        Assert.Equal(
            IsolationLevel.Serializable,
            caller.GetDbTransaction()
                .IsolationLevel);

        Assert.Equal(
            ConnectionState.Open,
            context.Database.GetDbConnection()
                .State);
    }
}

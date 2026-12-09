extern alias UserGroupsSample;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SampleReadSnapshot = UserGroupsSample::Doka.EntityFrameworkCore.NestedSet.Samples.SampleReadSnapshot;

namespace Doka.EntityFrameworkCore.NestedSet.Tests.Samples;

public sealed partial class SampleReadSnapshotTests
{
    /// <summary>A caller-owned open bypasses the armed physical-open callback and reads normally.</summary>
    /// <param name="cancel">Whether the armed after-open callback would cancel instead of throwing.</param>
    /// <returns>A task completing after the caller-owned connection and controls are checked.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RunAsync_CallerOwnedOpen_BypassesTheFailingOpenNotification(
        bool cancel
    )
    {
        // Arrange
        using var stop = new CancellationTokenSource();
        var observer = new FailingSnapshotOpenNotification(stop, cancel);
        await using var context = CreateObservedOpenContext(observer);
        await context.Database.OpenConnectionAsync(CancellationToken.None);
        observer.Armed = true;
        var readInvoked = false;

        // Act
        var result = await SampleReadSnapshot.RunAsync(
            context,
            _ =>
            {
                readInvoked = true;

                return Task.FromResult(1);
            },
            stop.Token);

        var state = context.Database.GetDbConnection()
            .State;

        await context.Database.CloseConnectionAsync();

        // Assert
        Assert.Equal(1, result);
        Assert.True(readInvoked);
        Assert.Equal(0, observer.FailedOpens);
        Assert.Null(context.Database.CurrentTransaction);
        Assert.Equal(ConnectionState.Open, state);
        Assert.Equal(
            ConnectionState.Closed,
            context.Database.GetDbConnection()
                .State);
    }

    /// <summary>A failure after a physical open closes the connection opened by this attempt.</summary>
    /// <returns>A task completing after physical connection cleanup is checked.</returns>
    [Fact]
    public async Task RunAsync_FailedAfterOpenNotification_ClosesOnlyTheOwnedPhysicalConnection()
    {
        // Arrange
        using var stop = new CancellationTokenSource();
        var observer = new FailingSnapshotOpenNotification(stop, false);
        await using var context = CreateObservedOpenContext(observer);
        observer.Armed = true;
        var readInvoked = false;

        // Act
        var error = await Record.ExceptionAsync(() => SampleReadSnapshot.RunAsync(
            context,
            _ =>
            {
                readInvoked = true;

                return Task.FromResult(1);
            },
            stop.Token));

        // Assert
        Assert.Same(observer.Failure, error);
        AssertOwnedOpenReleased(context, observer, readInvoked);
    }

    /// <summary>A cancellation after a physical open closes the connection opened by this attempt.</summary>
    /// <returns>A task completing after physical connection cleanup is checked.</returns>
    [Fact]
    public async Task RunAsync_CanceledAfterOpenNotification_ClosesOnlyTheOwnedPhysicalConnection()
    {
        // Arrange
        using var stop = new CancellationTokenSource();
        var observer = new FailingSnapshotOpenNotification(stop, true);
        await using var context = CreateObservedOpenContext(observer);
        observer.Armed = true;
        var readInvoked = false;

        // Act
        var error = await Record.ExceptionAsync(() => SampleReadSnapshot.RunAsync(
            context,
            _ =>
            {
                readInvoked = true;

                return Task.FromResult(1);
            },
            stop.Token));

        // Assert
        Assert.Equal(
            stop.Token,
            Assert.IsAssignableFrom<OperationCanceledException>(error)
                .CancellationToken);

        AssertOwnedOpenReleased(context, observer, readInvoked);
    }

    /// <summary>Creates an in-memory SQLite context observed by the failing open notification.</summary>
    private static SampleLifecycleContext CreateObservedOpenContext(
        FailingSnapshotOpenNotification observer
    ) => new(
        new DbContextOptionsBuilder<SampleLifecycleContext>()
            .UseSqlite("Data Source=:memory:")
            .AddInterceptors(observer)
            .Options);

    /// <summary>Asserts a failed physical open without a read, transaction or remaining open connection.</summary>
    /// <param name="context">The context whose read failed after the open notification.</param>
    /// <param name="observer">The failing open notification.</param>
    /// <param name="readInvoked">Whether the read callback ran.</param>
    private static void AssertOwnedOpenReleased(
        SampleLifecycleContext context,

        // WHY: This Assert helper reads the parameter only inside assertions, which is its whole purpose.
        // ReSharper disable once ParameterOnlyUsedForPreconditionCheck.Local
        FailingSnapshotOpenNotification observer,

        // WHY: This Assert helper reads the parameter only inside assertions, which is its whole purpose.
        // ReSharper disable once ParameterOnlyUsedForPreconditionCheck.Local
        bool readInvoked
    )
    {
        Assert.False(readInvoked);
        Assert.Equal(1, observer.FailedOpens);
        Assert.Null(context.Database.CurrentTransaction);
        Assert.Equal(
            ConnectionState.Closed,
            context.Database.GetDbConnection()
                .State);
    }

    /// <summary>Fails only after the real physical open, before EF finishes recording that open.</summary>
    private sealed class FailingSnapshotOpenNotification : DbConnectionInterceptor
    {
        private readonly bool _cancel;
        private readonly CancellationTokenSource _stop;

        /// <summary>Initializes the test probe with its explicit dependencies.</summary>
        public FailingSnapshotOpenNotification(
            CancellationTokenSource stop,
            bool cancel
        )
        {
            _stop = stop;
            _cancel = cancel;
        }

        /// <summary>Gets or sets whether setup has completed and the next physical open must fail.</summary>
        internal bool Armed { get; set; }

        /// <summary>Gets the number of deliberately failed physical-open notifications.</summary>
        internal int FailedOpens { get; private set; }

        /// <summary>Gets the exact exception expected to survive physical connection cleanup unchanged.</summary>
        internal SnapshotReadException Failure { get; } = new();

        /// <inheritdoc />
        public override async Task ConnectionOpenedAsync(
            DbConnection connection,
            ConnectionEndEventData eventData,
            CancellationToken cancellationToken = default
        )
        {
            if (!Armed)
            {
                return;
            }

            FailedOpens++;

            if (_cancel)
            {
                await _stop.CancelAsync();
                cancellationToken.ThrowIfCancellationRequested();
            }

            throw Failure;
        }
    }
}

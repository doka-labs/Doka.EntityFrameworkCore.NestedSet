extern alias UserGroupsSample;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Storage;
using AmbientTransaction = System.Transactions.Transaction;
using CommittableTransaction = System.Transactions.CommittableTransaction;
using SampleReadSnapshot = UserGroupsSample::Doka.EntityFrameworkCore.NestedSet.Samples.SampleReadSnapshot;

namespace Doka.EntityFrameworkCore.NestedSet.Tests.Samples;

public sealed partial class SampleReadSnapshotTests
{
    /// <summary>A customized connection without a native boundary reads under the owned snapshot.</summary>
    /// <param name="alreadyOpen">Whether the caller already owns an EF connection-open reference.</param>
    /// <returns>A task completing after native disposal and exact caller ownership have been checked.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RunAsync_CustomConnectionWithoutBoundary_ReadsUnderOwnedSnapshot(
        bool alreadyOpen
    )
    {
        // Arrange
        using var enlistment = new CommittableTransaction();
        await using var connection = new SnapshotEnlistmentConnection("none", enlistment);
        var arranged = await ArrangeEnlistmentContextAsync(connection, alreadyOpen);
        await using var provider = arranged.Provider;
        await using var context = arranged.Context;
        var reads = 0;
        IsolationLevel? isolation = null;

        // Act
        var result = await SampleReadSnapshot.RunAsync(
            context,
            _ =>
            {
                reads++;
                isolation = context.Database.CurrentTransaction?.GetDbTransaction()
                    .IsolationLevel;

                return Task.FromResult(42);
            },
            CancellationToken.None);

        var state = connection.State;
        var nativeConnection = connection.Begun?.Connection;

        if (alreadyOpen)
        {
            await context.Database.CloseConnectionAsync();
        }

        // Assert
        Assert.Equal(42, result);
        Assert.Equal(1, reads);
        Assert.Equal(IsolationLevel.Serializable, isolation);
        AssertCallerConnectionOwnership(context, connection, nativeConnection, alreadyOpen, state);
    }

    /// <summary>An ambient or enlisted native boundary is rejected and preserves the caller's open reference.</summary>
    /// <param name="boundary">The connection-local ambient or enlisted boundary introduced at native begin.</param>
    /// <param name="alreadyOpen">Whether the caller already owns an EF connection-open reference.</param>
    /// <returns>A task completing after native disposal and exact caller ownership have been checked.</returns>
    [Theory]
    [InlineData("ambient", false)]
    [InlineData("ambient", true)]
    [InlineData("enlisted", false)]
    [InlineData("enlisted", true)]
    public async Task RunAsync_CustomEnlistmentBoundary_IsRejectedAndPreservesConnectionOwnership(
        string boundary,
        bool alreadyOpen
    )
    {
        // Arrange
        using var enlistment = new CommittableTransaction();
        await using var connection = new SnapshotEnlistmentConnection(boundary, enlistment);
        var arranged = await ArrangeEnlistmentContextAsync(connection, alreadyOpen);
        await using var provider = arranged.Provider;
        await using var context = arranged.Context;
        var reads = 0;
        IsolationLevel? isolation = null;

        // Act
        var error = await Record.ExceptionAsync(() => SampleReadSnapshot.RunAsync(
            context,
            _ =>
            {
                reads++;

                // WHY: SampleReadSnapshot.RunAsync awaits this read before its task completes, and
                // Record.ExceptionAsync awaits that task before the context is disposed.
                // ReSharper disable once AccessToDisposedClosure
                isolation = context.Database.CurrentTransaction?.GetDbTransaction()
                    .IsolationLevel;

                return Task.FromResult(42);
            },
            CancellationToken.None));

        var state = connection.State;
        var nativeConnection = connection.Begun?.Connection;

        if (alreadyOpen)
        {
            await context.Database.CloseConnectionAsync();
        }

        // Assert
        Assert.Equal(
            "The SQLite read snapshot cannot attach inside an ambient or enlisted transaction.",
            Assert.IsType<InvalidOperationException>(error)
                .Message);

        Assert.Equal(0, reads);
        Assert.Null(isolation);
        AssertCallerConnectionOwnership(context, connection, nativeConnection, alreadyOpen, state);
    }

    /// <summary>Creates a context whose relational connection is replaced by the enlistment probe.</summary>
    /// <param name="connection">The probe connection carrying the native boundary.</param>
    /// <param name="alreadyOpen">Whether the caller opens its own EF connection reference first.</param>
    /// <returns>The owned service provider and the context that the caller disposes in reverse order.</returns>
    private static async Task<(ServiceProvider Provider, SampleLifecycleContext Context)> ArrangeEnlistmentContextAsync(
        SnapshotEnlistmentConnection connection,
        bool alreadyOpen
    )
    {
        var options = new DbContextOptionsBuilder<SampleLifecycleContext>().UseSqlite(connection);
        var services = new ServiceCollection();

        foreach (var extension in options.Options.Extensions)
        {
            extension.ApplyServices(services);
        }

        // WHY: Own this deliberate service replacement instead of adding its graph to EF's global cache.
        services.AddScoped<IRelationalConnection, SnapshotEnlistmentRelationalConnection>();
        var provider = services.BuildServiceProvider();
        var context = new SampleLifecycleContext(
            options.UseInternalServiceProvider(provider)
                .Options);

        if (alreadyOpen)
        {
            await context.Database.OpenConnectionAsync(CancellationToken.None);
        }

        return (provider, context);
    }

    /// <summary>Asserts released native work and the caller's exact connection-open reference.</summary>
    /// <param name="context">The context that ran the read.</param>
    /// <param name="connection">The probe connection.</param>
    /// <param name="nativeConnection">The connection of the native transaction after the read.</param>
    /// <param name="alreadyOpen">Whether the caller owned an EF connection-open reference.</param>
    /// <param name="state">The connection state observed directly after the read.</param>
    private static void AssertCallerConnectionOwnership(
        SampleLifecycleContext context,
        SnapshotEnlistmentConnection connection,
        DbConnection? nativeConnection,
        bool alreadyOpen,
        ConnectionState state
    )
    {
        Assert.Null(AmbientTransaction.Current);
        Assert.NotNull(connection.Begun);
        Assert.Null(nativeConnection);
        Assert.Null(context.Database.CurrentTransaction);
        Assert.Equal(
            alreadyOpen
                ? ConnectionState.Open
                : ConnectionState.Closed,
            state);

        Assert.Equal(ConnectionState.Closed, connection.State);
    }

    /// <summary>Introduces a provider-owned boundary without changing the global ambient transaction.</summary>
    private sealed class SnapshotEnlistmentConnection : SqliteConnection
    {
        private readonly string _boundary;
        private readonly CommittableTransaction _enlistment;

        /// <summary>Initializes the test probe with its explicit dependencies.</summary>
        public SnapshotEnlistmentConnection(
            string boundary,
            CommittableTransaction enlistment
        ) : base("Data Source=:memory:")
        {
            _boundary = boundary;
            _enlistment = enlistment;
        }

        /// <summary>Gets the native transaction that must be disposed even when EF rejects adoption.</summary>
        internal SqliteTransaction? Begun { get; private set; }

        /// <summary>Gets the customized ambient precondition after the native transaction has begun.</summary>
        internal AmbientTransaction? Ambient => Begun is not null && _boundary == "ambient"
            ? _enlistment
            : null;

        /// <summary>Gets the customized enlisted precondition after the native transaction has begun.</summary>
        internal AmbientTransaction? Enlisted => Begun is not null && _boundary == "enlisted"
            ? _enlistment
            : null;

        /// <inheritdoc />
        public override SqliteTransaction BeginTransaction(
            IsolationLevel isolationLevel,
            bool deferred
        )
        {
            Begun = base.BeginTransaction(isolationLevel, deferred);

            return Begun;
        }
    }

    /// <summary>Exercises the public relational extension seam with connection-specific transaction state.</summary>
    private sealed class SnapshotEnlistmentRelationalConnection : RelationalConnection
    {
        /// <summary>Initializes the test probe with its explicit dependencies.</summary>
        /// <param name="dependencies">The configured context's relational dependencies.</param>
        public SnapshotEnlistmentRelationalConnection(
            RelationalConnectionDependencies dependencies
        ) : base(dependencies) { }

        /// <inheritdoc />
        public override AmbientTransaction? CurrentAmbientTransaction
            => ((SnapshotEnlistmentConnection)DbConnection).Ambient;

        /// <inheritdoc />
        public override AmbientTransaction? EnlistedTransaction
        {
            get => ((SnapshotEnlistmentConnection)DbConnection).Enlisted;
            protected set => base.EnlistedTransaction = value;
        }

        /// <inheritdoc />
        protected override DbConnection CreateDbConnection() => new SqliteConnection(GetValidatedConnectionString());
    }
}

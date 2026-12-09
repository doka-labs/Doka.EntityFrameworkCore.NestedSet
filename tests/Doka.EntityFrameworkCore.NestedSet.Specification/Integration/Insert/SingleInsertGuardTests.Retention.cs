namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SingleInsertGuardTests
{
    /// <summary>Partial root and owned tracking failures release hidden references in a live context.</summary>
    /// <param name="owned">Whether the failure occurs while tracking the owned payload.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailSingleTrackingInputAsync_RejectedSingleTracking_ReleasesInputReferences(
        bool owned
    )
    {
        // Arrange
        await using var database = new ModelCompatibilityDatabase();
        await using var context = await database.CreateContextAsync<SingleIdentityContext>(
            Engine,
            static options => new SingleIdentityContext(options),
            cancellationToken: TestContext.Current.CancellationToken);

        var marker = new UnrelatedRow { Id = 701 };
        await context.AddAsync(marker, CancellationToken.None);
        await context.SaveChangesAsync(CancellationToken.None);

        // Act
        var rejected = await FailSingleTrackingInputAsync(
            context,
            owned,
            cancellationToken: TestContext.Current.CancellationToken);

        // WHY: Async completion can resume this observer inside the producer's exception stack. Yield once
        // so those active frames finish before measuring references held by the live context.
        await Task.Yield();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        GC.WaitForPendingFinalizers();
        GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);

        // Assert
        Assert.True(rejected.Restored);
        Assert.False(rejected.Root.IsAlive);
        Assert.False(rejected.Owned.IsAlive);
        Assert.Same(
            marker,
            Assert.Single(context.ChangeTracker.Entries())
                .Entity);

        Assert.Empty(
            await context
                .Set<SingleIdentityNode>()
                .AsNoTracking()
                .ToArrayAsync(CancellationToken.None));

        Assert.Equal(
            1,
            await context
                .Set<UnrelatedRow>()
                .CountAsync(CancellationToken.None));

        GC.KeepAlive(context);
    }

    /// <summary>Ends every caller-owned strong reference before the live-context retention observation.</summary>
    /// <param name="context">The context that runs the database work.</param>
    /// <param name="owned">Whether the fault fires for the owned payload instead of the root.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static async Task<(WeakReference Root, WeakReference Owned, bool Restored)> FailSingleTrackingInputAsync(
        SingleIdentityContext context,

        // WHY: owned selects the entry that the injected tracking failure targets; the throw is that fault, not a
        // precondition.
        // ReSharper disable once ParameterOnlyUsedForPreconditionCheck.Local
        bool owned,
        CancellationToken cancellationToken
    )
    {
        var treeId = Guid.NewGuid();
        var input = NewCustomInput(treeId);
        var rootReference = new WeakReference(input);
        var ownedReference = new WeakReference(input.Details);
        var failure = new InvalidOperationException("Injected single insertion reference-retention probe.");
        EventHandler<EntityTrackingEventArgs> callback = (_, args) =>
        {
            // WHY: The callback reads input on purpose; the test clears it afterwards so collection proves nothing else
            // retains it.
            // ReSharper disable once AccessToModifiedClosure
            if (input is not null
                && ReferenceEquals(
                    args.Entry.Entity,
                    owned

                        // WHY: The handler reads the input of the current attempt, not the one at subscription.
                        // ReSharper disable once AccessToModifiedClosure
                        ? input.Details

                        // WHY: The handler reads the input of the current attempt, not the one at subscription.
                        // ReSharper disable once AccessToModifiedClosure
                        : input))
            {
                throw failure;
            }
        };

        context.ChangeTracker.Tracking += callback;
        Exception? error;

        try
        {
            error = await Record.ExceptionAsync(() =>
            {
                ArgumentNullException.ThrowIfNull(input);

                return context
                    .NestedSet<SingleIdentityNode>()
                    .InsertRootAsync(input, Guid.Empty, cancellationToken);
            });
        }
        finally
        {
            // WHY: The probe must measure EF's native storage rather than its own callback closure.
            context.ChangeTracker.Tracking -= callback;
        }

        var restored = ReferenceEquals(error, failure)
            && (input.Id.Value, input.TreeId, input.ParentId?.Value, input.Left, input.Right, input.Depth,
                input.Position)
            == (3, treeId, 8, 71, 72, 3, 4);

        // WHY: An asynchronous provider can resume the observer before this producing frame unwinds.
        // Clear the test callback's captured input so collection measures only the live context's references.
        input = null;

        // WHY: The asynchronous state machine keeps this local alive; clearing it releases the exception.
        // ReSharper disable once RedundantAssignment
        error = null;

        return (rootReference, ownedReference, restored);
    }
}

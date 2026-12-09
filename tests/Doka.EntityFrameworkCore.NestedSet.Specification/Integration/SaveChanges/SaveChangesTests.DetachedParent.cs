namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SaveChangesTests
{
    /// <summary>A detached old parent and cleared reference do not invalidate an explicitly marked Parent.</summary>
    /// <param name="automaticDetection">Whether automatic change detection is enabled for the save.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChangesAsync_DetachedOldParentMove_PreservesMarkedIntent(
        bool automaticDetection
    )
    {
        // Arrange
        await using var database = await CreateNavigationDatabaseAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        await SeedDetachedParentSiblingAsync(database, cancellationToken: TestContext.Current.CancellationToken);
        var callback = new SaveBoundaryCallback();
        var probe = new NavigationWriteProbe();
        await using var context = await CreateNavigationContextAsync(
            database,
            wrapped: true,
            cancellationToken: TestContext.Current.CancellationToken,
            callback,
            probe);

        var move = await ArrangeDetachedParentMoveAsync(
            context,
            automaticDetection,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var saved = await context.SaveChangesAsync(CancellationToken.None);
        var storedAfter = await ReadPreparedOwnerStoreAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(saved > 0);
        Assert.Equal(
            move.Target.Id,
            storedAfter.Nodes.Single(node => node.Id == move.Child.Id)
                .ParentId);

        Assert.Equal("detached parent payload", storedAfter.Note);
        AssertDetachedParentContext(context, move, storedAfter, automaticDetection);
    }

    /// <summary>A callback change of the marked Parent after a detached old parent is rejected before writes.</summary>
    /// <param name="automaticDetection">Whether automatic change detection is enabled for the save.</param>
    /// <param name="callbackChange">Whether the callback retargets the reference or clears the scalar Parent.</param>
    [Theory]
    [InlineData(false, "target")]
    [InlineData(true, "target")]
    [InlineData(false, "null")]
    [InlineData(true, "null")]
    public async Task SaveChangesAsync_DetachedOldParentMoveWithUnplannedCallback_IsRejectedBeforeWrites(
        bool automaticDetection,
        string callbackChange
    )
    {
        // Arrange
        await using var database = await CreateNavigationDatabaseAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        await SeedDetachedParentSiblingAsync(database, cancellationToken: TestContext.Current.CancellationToken);
        var callback = new SaveBoundaryCallback();
        var probe = new NavigationWriteProbe();
        await using var context = await CreateNavigationContextAsync(
            database,
            wrapped: true,
            cancellationToken: TestContext.Current.CancellationToken,
            callback,
            probe);

        var move = await ArrangeDetachedParentMoveAsync(
            context,
            automaticDetection,
            cancellationToken: TestContext.Current.CancellationToken);

        var storedBefore = await ReadPreparedOwnerStoreAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        callback.OnSaving = _ =>
        {
            if (callbackChange == "target")
            {
                move.Child.Parent = move.Unexpected;
            }
            else
            {
                // WHY: An initially cleared reference does not authorize clearing the planned scalar Parent.
                move.Child.ParentId = null;
            }
        };

        // Act
        var error = await Record.ExceptionAsync(() => context.SaveChangesAsync(CancellationToken.None));
        var storedAfter = await ReadPreparedOwnerStoreAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(
            NestedSetErrorCode.InvalidContext,
            Assert.IsType<NestedSetException>(error)
                .Code);

        Assert.Equal(0, probe.Writes);
        Assert.Equal(storedBefore.Nodes, storedAfter.Nodes);
        Assert.Equal(storedBefore.Note, storedAfter.Note);
        AssertDetachedParentContext(context, move, storedAfter, automaticDetection);
    }

    /// <summary>Adds a third child below the root that a callback can choose as an unplanned parent.</summary>
    /// <param name="database">The isolated database owned by the test.</param>
    /// <param name="cancellationToken">The caller's token for setup work.</param>
    private static async Task SeedDetachedParentSiblingAsync(
        TestDatabase database,
        CancellationToken cancellationToken
    )
    {
        await using var setup = await CreateNavigationContextAsync(
            database,
            wrapped: true,
            cancellationToken: cancellationToken);

        await setup
            .NestedSet<NavigationNode>()
            .ForScope(1)
            .InsertChildAsync(
                new NavigationNode
                {
                    Id = 4,
                    Name = "Charlie",
                },
                1,
                CancellationToken.None);
    }

    /// <summary>
    /// Detaches the old parent, clears the child's reference, marks the new scalar Parent and changes a payload.
    /// </summary>
    /// <param name="context">The context that saves the move.</param>
    /// <param name="automaticDetection">Whether automatic change detection is enabled for the save.</param>
    /// <param name="cancellationToken">The caller's token for setup work.</param>
    /// <returns>The moved child, its targets and the detached root entry.</returns>
    private static async Task<DetachedParentMove> ArrangeDetachedParentMoveAsync(
        DbContext context,
        bool automaticDetection,
        CancellationToken cancellationToken
    )
    {
        var root = await context
            .Set<NavigationNode>()
            .Include(node => node.Children)
            .SingleAsync(node => node.Id == 1, cancellationToken);

        var child = root.Children.Single(node => node.Id == 2);
        var target = root.Children.Single(node => node.Id == 3);
        var unexpected = root.Children.Single(node => node.Id == 4);
        var note = await context
            .Set<NavigationNote>()
            .SingleAsync(cancellationToken);

        context.ChangeTracker.AutoDetectChangesEnabled = false;
        var rootEntry = context.Entry(root);
        var parent = context
            .Entry(child)
            .Property(node => node.ParentId);

        var noteValue = context
            .Entry(note)
            .Property(value => value.Value);

        rootEntry.State = EntityState.Detached;
        child.Parent = null;
        child.ParentId = target.Id;
        parent.IsModified = true;
        noteValue.CurrentValue = "detached parent payload";
        context.ChangeTracker.AutoDetectChangesEnabled = automaticDetection;

        return new DetachedParentMove(child, target, unexpected, rootEntry);
    }

    /// <summary>Asserts the detached root, a valid persisted tree and the restored detection setting.</summary>
    /// <param name="context">The context that saved the move.</param>
    /// <param name="move">The arranged move.</param>
    /// <param name="storedAfter">The persisted state after the save.</param>
    /// <param name="automaticDetection">Whether automatic change detection was enabled for the save.</param>
    private static void AssertDetachedParentContext(
        DbContext context,
        DetachedParentMove move,
        PreparedOwnerStoreState storedAfter,
        bool automaticDetection
    )
    {
        Assert.Equal(EntityState.Detached, move.RootEntry.State);
        Assert.Equal(0, storedAfter.Issues);
        Assert.Equal(automaticDetection, context.ChangeTracker.AutoDetectChangesEnabled);
    }

    /// <summary>Holds the moved child, its planned and unplanned parents and the detached old parent.</summary>
    /// <param name="Child">The child whose scalar Parent is marked.</param>
    /// <param name="Target">The planned new parent.</param>
    /// <param name="Unexpected">The sibling a callback may choose as an unplanned parent.</param>
    /// <param name="RootEntry">The entry of the detached old parent.</param>
    private sealed record DetachedParentMove(
        NavigationNode Child,
        NavigationNode Target,
        NavigationNode Unexpected,
        EntityEntry RootEntry
    );
}

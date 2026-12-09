namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SaveChangesTests
{
    /// <summary>A restored known native member remains usable for an ordinary follow-up payload save.</summary>
    /// <param name="leavesTarget">Whether the independent member B leaves the shared target owner.</param>
    /// <param name="hierarchyFailure">Whether the first save fails in the hierarchy rather than the payload.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task SaveChangesAsync_MixedPayloadOwnerRollbackWithDetachedNativeMember_SavesFollowupPayload(
        bool leavesTarget,
        bool hierarchyFailure
    )
    {
        // Arrange
        await using var database = await CreateNavigationDatabaseAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        await SeedMixedPayloadOwnerMemberAsync(
            database,
            leavesTarget,
            cancellationToken: TestContext.Current.CancellationToken);

        var callback = new SaveBoundaryCallback();
        var probe = new NavigationWriteProbe();
        var (failure, expectedError) = CreatePayloadOwnerRecoveryFailure(hierarchyFailure);
        await using var context = await CreateNavigationContextAsync(
            database,
            wrapped: true,
            cancellationToken: TestContext.Current.CancellationToken,
            callback,
            failure,
            probe);

        var rollback = await ArrangeMixedPayloadOwnerRollbackAsync(
            database,
            context,
            callback,
            failure,
            leavesTarget,
            cancellationToken: TestContext.Current.CancellationToken);

        rollback.Graph.B.State = EntityState.Detached;

        // WHY: Cancel only the unrelated order edit so this follow-up tests ordinary payload persistence.
        rollback.Graph.A.Entry.Property(node => node.Name)
            .IsModified = false;

        rollback.Graph.A.Note.CurrentValue = "following payload";

        // Act
        var saved = await context.SaveChangesAsync(CancellationToken.None);
        var storedAfter = await ReadPreparedOwnerStoreAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        var assignmentsAfter = await ReadMixedPayloadOwnerAssignmentsAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.True(saved > 0);
        Assert.Equal("following payload", storedAfter.Note);
        AssertMixedPayloadOwnerRollback(context, rollback, expectedError, leavesTarget);
        Assert.Equal(rollback.StoredBefore.Nodes, storedAfter.Nodes);
        Assert.Equal(rollback.AssignmentsBefore, assignmentsAfter);
        Assert.Equal(0, storedAfter.Issues);
    }

    /// <summary>
    /// A detached pending raw member remains guarded, so the follow-up save is rejected before writes.
    /// </summary>
    /// <param name="leavesTarget">Whether the independent member B leaves the shared target owner.</param>
    /// <param name="hierarchyFailure">Whether the first save fails in the hierarchy rather than the payload.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task SaveChangesAsync_MixedPayloadOwnerRollbackWithDetachedRawMember_RejectsFollowup(
        bool leavesTarget,
        bool hierarchyFailure
    )
    {
        // Arrange
        await using var database = await CreateNavigationDatabaseAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        await SeedMixedPayloadOwnerMemberAsync(
            database,
            leavesTarget,
            cancellationToken: TestContext.Current.CancellationToken);

        var callback = new SaveBoundaryCallback();
        var probe = new NavigationWriteProbe();
        var (failure, expectedError) = CreatePayloadOwnerRecoveryFailure(hierarchyFailure);
        await using var context = await CreateNavigationContextAsync(
            database,
            wrapped: true,
            cancellationToken: TestContext.Current.CancellationToken,
            callback,
            failure,
            probe);

        var rollback = await ArrangeMixedPayloadOwnerRollbackAsync(
            database,
            context,
            callback,
            failure,
            leavesTarget,
            cancellationToken: TestContext.Current.CancellationToken);

        rollback.Graph.A.Entry.State = EntityState.Detached;
        rollback.Graph.A.Note.CurrentValue = "following payload";
        var writesBeforeFollowup = probe.Writes;

        // Act
        var error = await Record.ExceptionAsync(() => context.SaveChangesAsync(CancellationToken.None));
        var storedAfter = await ReadPreparedOwnerStoreAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        var assignmentsAfter = await ReadMixedPayloadOwnerAssignmentsAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(
            NestedSetErrorCode.InvalidContext,
            Assert.IsType<NestedSetException>(error)
                .Code);

        Assert.Equal(writesBeforeFollowup, probe.Writes);
        Assert.Equal(rollback.StoredBefore.Note, storedAfter.Note);
        AssertMixedPayloadOwnerRollback(context, rollback, expectedError, leavesTarget);
        Assert.Equal(rollback.StoredBefore.Nodes, storedAfter.Nodes);
        Assert.Equal(rollback.AssignmentsBefore, assignmentsAfter);
        Assert.Equal(0, storedAfter.Issues);
    }

    /// <summary>
    /// Runs the first failing save that leaves raw A pending and returns B to its installed native relationship.
    /// </summary>
    /// <param name="database">The isolated database owned by the test.</param>
    /// <param name="context">The context whose first save fails.</param>
    /// <param name="callback">The save callback that stages both application writes.</param>
    /// <param name="failure">The interceptor that fails the first save.</param>
    /// <param name="leavesTarget">Whether the independent member B leaves the shared target owner.</param>
    /// <param name="cancellationToken">The caller's token for setup work.</param>
    /// <returns>The graph, the persisted state before the failure and the first save's observations.</returns>
    private static async Task<MixedPayloadOwnerRollback> ArrangeMixedPayloadOwnerRollbackAsync(
        TestDatabase database,
        DbContext context,
        SaveBoundaryCallback callback,
        IInterceptor failure,
        bool leavesTarget,
        CancellationToken cancellationToken
    )
    {
        ArmPayloadOwnerHierarchyFailure(context, failure);
        var graph = await PrepareMixedPayloadOwnerGraphAsync(context, cancellationToken: cancellationToken);
        var storedBefore = await ReadPreparedOwnerStoreAsync(database, cancellationToken: cancellationToken);
        var assignmentsBefore = await ReadMixedPayloadOwnerAssignmentsAsync(
            database,
            cancellationToken: cancellationToken);

        callback.OnSaving = _ =>
        {
            callback.OnSaving = null;
            StageMixedPayloadOwnerWrites(graph, leavesTarget);
        };

        // WHY: This rollback leaves raw A pending but returns B to its independently installed native relationship.
        var firstError = await Record.ExceptionAsync(() => context.SaveChangesAsync(CancellationToken.None));
        var nativeAfterFailure = PayloadOwnerNativeMembers(context, graph.A.Target);

        return new MixedPayloadOwnerRollback(graph, storedBefore, assignmentsBefore, firstError, nativeAfterFailure);
    }

    /// <summary>Asserts the first failure and the native and CLR members it left in place.</summary>
    /// <param name="context">The context of the failed and follow-up saves.</param>
    /// <param name="rollback">The arranged rollback and its observations.</param>
    /// <param name="expectedError">The failure the first save had to surface.</param>
    /// <param name="leavesTarget">Whether the independent member B leaves the shared target owner.</param>
    private static void AssertMixedPayloadOwnerRollback(
        DbContext context,
        MixedPayloadOwnerRollback rollback,
        Exception expectedError,
        bool leavesTarget
    )
    {
        var graph = rollback.Graph;
        Assert.Same(expectedError, rollback.FirstError);
        Assert.DoesNotContain(graph.A.Node, rollback.NativeAfterFailure);
        Assert.Equal(leavesTarget, rollback.NativeAfterFailure.Contains(graph.B.Entity));
        Assert.Contains(graph.A.Node, graph.A.Target.Nodes);
        Assert.Equal(leavesTarget, graph.A.Target.Nodes.Contains(graph.B.Entity));
        Assert.False(context.ChangeTracker.AutoDetectChangesEnabled);
    }

    /// <summary>Holds the graph of a failed mixed save and the state captured around the failure.</summary>
    /// <param name="Graph">The tracked graph of the two application writes.</param>
    /// <param name="StoredBefore">The persisted state before the failing save.</param>
    /// <param name="AssignmentsBefore">The persisted owner assignments before the failing save.</param>
    /// <param name="FirstError">The failure surfaced by the first save.</param>
    /// <param name="NativeAfterFailure">The native owner members after the failure.</param>
    private sealed record MixedPayloadOwnerRollback(
        MixedPayloadOwnerGraph Graph,
        PreparedOwnerStoreState StoredBefore,
        MixedPayloadOwnerAssignment[] AssignmentsBefore,
        Exception? FirstError,
        object[] NativeAfterFailure
    );
}

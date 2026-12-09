namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SaveChangesTests
{
    /// <summary>
    /// A persisted, explicitly marked ordinary FK authorizes the prepared owner's later detached member.
    /// </summary>
    /// <param name="coordinated">Whether the first save also contains a coordinated order change.</param>
    /// <param name="wrapped">Whether the context uses NestedSetDbContext's save overrides.</param>
    /// <param name="synchronous">Whether both saves use the synchronous save path.</param>
    [Theory]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    public async Task SaveNavigationAsync_MarkedPayloadOwnerSnapshot_AuthorizesDetachedMember(
        bool coordinated,
        bool wrapped,
        bool synchronous
    )
    {
        // Arrange
        await using var database = await CreateNavigationDatabaseAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        await SeedPayloadOwnersAsync(
            database,
            assigned: true,
            cancellationToken: TestContext.Current.CancellationToken);

        var probe = new NavigationWriteProbe();
        await using var context = await CreateNavigationContextAsync(
            database,
            wrapped,
            cancellationToken: TestContext.Current.CancellationToken,
            probe);

        var snapshot = await ArrangePayloadOwnerSnapshotAsync(
            context,
            marked: true,
            coordinated,
            synchronous,
            cancellationToken: TestContext.Current.CancellationToken);

        await using var verification = await CreateNavigationContextAsync(
            database,
            wrapped: true,
            cancellationToken: TestContext.Current.CancellationToken);

        var storedAfterSave = await ReadPayloadOwnerNodeAsync(
            verification,
            snapshot.Node.Id,
            cancellationToken: TestContext.Current.CancellationToken);

        snapshot.NodeEntry.State = EntityState.Detached;
        snapshot.NoteValue.CurrentValue = "following payload";

        // Act
        await SaveNavigationAsync(context, synchronous, cancellationToken: TestContext.Current.CancellationToken);

        var followup = await ReadPayloadOwnerFollowupAsync(
            verification,
            snapshot.Node,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.False(snapshot.SnapshotBefore);
        Assert.Equal(
            coordinated
                ? "Zulu"
                : "Alpha",
            storedAfterSave.Name);

        Assert.True(snapshot.SnapshotAfter);
        Assert.Equal(2, storedAfterSave.PayloadOwnerId);
        Assert.Equal("following payload", followup.Note);
        Assert.Equal(storedAfterSave.PayloadOwnerId, followup.PayloadOwnerId);
        Assert.Contains(snapshot.Node, snapshot.Target.Nodes);
        Assert.Empty(followup.Validation.Issues);
        Assert.Equal(0, snapshot.Detections());
        Assert.False(context.ChangeTracker.AutoDetectChangesEnabled);
    }

    /// <summary>An FK that was never persisted cannot authorize the prepared owner's later detached member.</summary>
    /// <param name="coordinated">Whether the first save also contains a coordinated order change.</param>
    /// <param name="wrapped">Whether the context uses NestedSetDbContext's save overrides.</param>
    /// <param name="synchronous">Whether both saves use the synchronous save path.</param>
    [Theory]
    [InlineData(true, true, false)]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    public async Task SaveNavigationAsync_UnmarkedPayloadOwnerSnapshot_RejectsDetachedMember(
        bool coordinated,
        bool wrapped,
        bool synchronous
    )
    {
        // Arrange
        await using var database = await CreateNavigationDatabaseAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        await SeedPayloadOwnersAsync(
            database,
            assigned: true,
            cancellationToken: TestContext.Current.CancellationToken);

        var probe = new NavigationWriteProbe();
        await using var context = await CreateNavigationContextAsync(
            database,
            wrapped,
            cancellationToken: TestContext.Current.CancellationToken,
            probe);

        var snapshot = await ArrangePayloadOwnerSnapshotAsync(
            context,
            marked: false,
            coordinated,
            synchronous,
            cancellationToken: TestContext.Current.CancellationToken);

        await using var verification = await CreateNavigationContextAsync(
            database,
            wrapped: true,
            cancellationToken: TestContext.Current.CancellationToken);

        var storedAfterSave = await ReadPayloadOwnerNodeAsync(
            verification,
            snapshot.Node.Id,
            cancellationToken: TestContext.Current.CancellationToken);

        snapshot.NodeEntry.State = EntityState.Detached;
        snapshot.NoteValue.CurrentValue = "following payload";
        var writesBeforeFollowup = probe.Writes;

        // Act
        var error = await Record.ExceptionAsync(() => SaveNavigationAsync(
            context,
            synchronous,
            cancellationToken: TestContext.Current.CancellationToken));

        var followup = await ReadPayloadOwnerFollowupAsync(
            verification,
            snapshot.Node,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.False(snapshot.SnapshotBefore);
        Assert.Equal(
            coordinated
                ? "Zulu"
                : "Alpha",
            storedAfterSave.Name);

        Assert.False(snapshot.SnapshotAfter);
        Assert.Equal(1, storedAfterSave.PayloadOwnerId);
        Assert.Equal(
            NestedSetErrorCode.InvalidContext,
            Assert.IsType<NestedSetException>(error)
                .Code);

        Assert.Equal(writesBeforeFollowup, probe.Writes);
        Assert.Equal("original", followup.Note);
        Assert.Equal(storedAfterSave.PayloadOwnerId, followup.PayloadOwnerId);
        Assert.Contains(snapshot.Node, snapshot.Target.Nodes);
        Assert.Empty(followup.Validation.Issues);
        Assert.Equal(0, snapshot.Detections());
        Assert.False(context.ChangeTracker.AutoDetectChangesEnabled);
    }

    /// <summary>
    /// Assigns node 2 to payload owner 2, optionally marks the raw FK, and persists that first save.
    /// </summary>
    /// <param name="context">The context of both saves.</param>
    /// <param name="marked">Whether the raw FK setter is explicitly marked as modified.</param>
    /// <param name="coordinated">Whether the first save also contains a coordinated order change.</param>
    /// <param name="synchronous">Whether the first save uses the synchronous save path.</param>
    /// <param name="cancellationToken">The caller's token for setup work.</param>
    /// <returns>The tracked member, its owner and the observations of the first save.</returns>
    private static async Task<PayloadOwnerSnapshot> ArrangePayloadOwnerSnapshotAsync(
        DbContext context,
        bool marked,
        bool coordinated,
        bool synchronous,
        CancellationToken cancellationToken
    )
    {
        var node = await context
            .Set<NavigationNode>()
            .SingleAsync(value => value.Id == 2, cancellationToken);

        var target = await context
            .Set<NavigationPayloadOwner>()
            .Include(value => value.Nodes)
            .SingleAsync(value => value.Scope == node.Scope && value.Id == 2, cancellationToken);

        var note = await context
            .Set<NavigationNote>()
            .SingleAsync(cancellationToken);

        context.ChangeTracker.AutoDetectChangesEnabled = false;
        var nodeEntry = context.Entry(node);
        var name = nodeEntry.Property(value => value.Name);
        var payloadOwner = nodeEntry.Property(value => value.PayloadOwnerId);
        var noteValue = context
            .Entry(note)
            .Property(value => value.Value);

        var detections = 0;
        context.ChangeTracker.DetectedAllChanges += (_, _) => detections++;

        if (coordinated)
        {
            node.Name = "Zulu";
            name.IsModified = true;
        }

        node.PayloadOwnerId = target.Id;

        if (marked)
        {
            // WHY: Mark the raw setter through its retained property; CurrentValue would perform FK fixup itself.
            payloadOwner.IsModified = true;
        }

        target.Nodes.Add(node);
        var snapshotBefore = PayloadOwnerSnapshotContains(context, target, node);

        // WHY: This first save is the persistence precondition for testing a later detached collection member.
        await SaveNavigationAsync(context, synchronous, cancellationToken: cancellationToken);

        return new PayloadOwnerSnapshot(
            node,
            target,
            nodeEntry,
            noteValue,
            snapshotBefore,
            PayloadOwnerSnapshotContains(context, target, node),
            () => detections);
    }

    /// <summary>Reads the persisted name and payload owner of one node.</summary>
    /// <param name="verification">An independent context of the same database.</param>
    /// <param name="nodeId">The node to read.</param>
    /// <param name="cancellationToken">The caller's token for the read.</param>
    /// <returns>The persisted name and payload owner.</returns>
    private static Task<StoredPayloadOwnerNode> ReadPayloadOwnerNodeAsync(
        DbContext verification,
        int nodeId,
        CancellationToken cancellationToken
    ) => verification
        .Set<NavigationNode>()
        .Where(value => value.Id == nodeId)
        .Select(value => new StoredPayloadOwnerNode(value.Name, value.PayloadOwnerId))
        .SingleAsync(cancellationToken);

    /// <summary>
    /// Reads the persisted note, the node's payload owner and the tree validation after the follow-up.
    /// </summary>
    /// <param name="verification">An independent context of the same database.</param>
    /// <param name="node">The detached member.</param>
    /// <param name="cancellationToken">The caller's token for the reads.</param>
    /// <returns>The persisted follow-up state.</returns>
    private static async Task<PayloadOwnerFollowup> ReadPayloadOwnerFollowupAsync(
        DbContext verification,
        NavigationNode node,
        CancellationToken cancellationToken
    )
    {
        var storedNote = await verification
            .Set<NavigationNote>()
            .Select(value => value.Value)
            .SingleAsync(cancellationToken);

        var storedOwner = await verification
            .Set<NavigationNode>()
            .Where(value => value.Id == node.Id)
            .Select(value => value.PayloadOwnerId)
            .SingleAsync(cancellationToken);

        var validation = await verification
            .NestedSet<NavigationNode>()
            .ForScope(node.Scope)
            .InTree(s_treeId)
            .ValidateAsync(NestedSetValidationLevel.Full, cancellationToken);

        return new PayloadOwnerFollowup(storedNote, storedOwner, validation);
    }

    /// <summary>Holds the tracked member of a persisted owner assignment and the first save's observations.</summary>
    /// <param name="Node">The tracked member.</param>
    /// <param name="Target">The tracked payload owner.</param>
    /// <param name="NodeEntry">The member's entry.</param>
    /// <param name="NoteValue">The note payload changed by the follow-up save.</param>
    /// <param name="SnapshotBefore">Whether the owner's snapshot contained the member before the first save.</param>
    /// <param name="SnapshotAfter">Whether the owner's snapshot contained the member after the first save.</param>
    /// <param name="Detections">Reads how often a complete change detection ran.</param>
    private sealed record PayloadOwnerSnapshot(
        NavigationNode Node,
        NavigationPayloadOwner Target,
        EntityEntry<NavigationNode> NodeEntry,
        PropertyEntry<NavigationNote, string> NoteValue,
        bool SnapshotBefore,
        bool SnapshotAfter,
        Func<int> Detections
    );

    /// <summary>Holds the persisted state after a follow-up save.</summary>
    /// <param name="Note">The persisted note payload.</param>
    /// <param name="PayloadOwnerId">The persisted payload owner of the member.</param>
    /// <param name="Validation">The full validation of the member's tree.</param>
    private sealed record PayloadOwnerFollowup(
        string Note,
        int? PayloadOwnerId,
        NestedSetValidationReport Validation
    );

    /// <summary>Holds the persisted name and payload owner of one node.</summary>
    /// <param name="Name">The persisted order name.</param>
    /// <param name="PayloadOwnerId">The persisted payload owner.</param>
    private sealed record StoredPayloadOwnerNode(
        string Name,
        int? PayloadOwnerId
    );
}

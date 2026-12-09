using Microsoft.EntityFrameworkCore.Update;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Protects sparse input collection receipts and the validated owned-graph cleanup boundary.</summary>
public sealed partial class InputNavigationRollbackTests
{
    /// <summary>Completed detached waves retain only the original null or replaced collection storage.</summary>
    /// <param name="initiallyNull">Whether the input collection starts literally null instead of empty.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CaptureRelationships_CompletedWaveRollback_RestoresReplacedInputCollection(
        bool initiallyNull
    )
    {
        // Arrange
        await using var context = new RollbackContext();
        var original = initiallyNull
            ? null
            : new List<RollbackNode>();

        var input = new RollbackNode
        {
            Id = 1,
            Children = original,
        };

        var entry = context.Entry(input);
        List<RollbackNode> replacement = [];
        var writes = new NestedSetCallbackWrites();
        var introducedEntries = new HashSet<IUpdateEntry>(
            [NestedSetInsertionContract.Instance.Entry(entry)],
            ReferenceEqualityComparer.Instance);

        var introducedEntities = new HashSet<object>([input], ReferenceEqualityComparer.Instance);

        // Act
        writes.CaptureRelationships(entry);
        entry.State = EntityState.Added;
        var identity = NestedSetInsertionTracking.Capture(entry);

        // WHY: AcceptAllChanges performs the same public EF state transition as a successful native save;
        // this unit isolates the completed-wave journal without introducing unrelated database work.
        context.ChangeTracker.AcceptAllChanges();
        input.Children = replacement;
        writes.RecordSavedRelationships([identity], introducedEntries, introducedEntities);
        identity.PrepareDetach();
        identity.Detach();
        var completedCollection = input.Children;
        var completedState = entry.State;
        writes.Restore();

        // Assert
        Assert.Same(replacement, completedCollection);
        Assert.Equal(EntityState.Detached, completedState);
        Assert.Same(original, input.Children);

        if (original is not null)
        {
            Assert.Empty(original);
        }

        Assert.Empty(replacement);
        Assert.Equal(EntityState.Detached, entry.State);
        Assert.Empty(
            context
                .GetService<IUpdateAdapterFactory>()
                .Create()
                .Entries);

        Assert.False(context.ChangeTracker.AutoDetectChangesEnabled);
        Assert.Equal(
            ConnectionState.Closed,
            context.Database.GetDbConnection()
                .State);
    }

    /// <summary>A fully validated owned graph has its initially empty ordinary link set and then reset.</summary>
    /// <param name="changePayload">Whether the caller changes mapped application data before rollback.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StageBatch_ValidatedOwnedGraphRollback_ResetsTheStagedLink(
        bool changePayload
    )
    {
        // Arrange
        await using var context = new RollbackContext();
        var graph = ArrangeOwnedGraph(context, populatedForeignReference: false);

        // Act
        graph.Plan.StageBatch(graph.Destination, 0, 1, graph.Writes, CancellationToken.None);
        var ownerAfterStage = graph.Payload.Owner;

        if (changePayload)
        {
            // WHY: Ordinary application edits remain caller-owned across the rollback.
            graph.Payload.Value = "Application edit";
        }

        graph.Plan.Restore();
        graph.Writes.Restore();

        // Assert
        Assert.Same(graph.ExistingOwner, ownerAfterStage);
        AssertOwnedGraphRestored(context, graph, changePayload);
    }

    /// <summary>A graph with an invalid foreign link is rejected and its link is never reset.</summary>
    /// <param name="changePayload">Whether the caller changes mapped application data before rollback.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StageBatch_ForeignOwnedGraphRollback_IsRejectedWithoutResettingTheLink(
        bool changePayload
    )
    {
        // Arrange
        await using var context = new RollbackContext();
        var graph = ArrangeOwnedGraph(context, populatedForeignReference: true);

        // Act
        var error = Record.Exception(() => graph.Plan.StageBatch(
            graph.Destination,
            0,
            1,
            graph.Writes,
            CancellationToken.None));

        var ownerAfterStage = graph.Payload.Owner;

        if (changePayload)
        {
            // WHY: Ordinary application edits remain caller-owned even if graph validation rejected staging.
            graph.Payload.Value = "Application edit";
        }

        graph.Plan.Restore();
        graph.Writes.Restore();

        // Assert
        Assert.Equal(
            NestedSetErrorCode.InvalidImport,
            Assert.IsType<NestedSetException>(error)
                .Code);

        Assert.Same(graph.OriginalForeignOwner, ownerAfterStage);
        AssertOwnedGraphRestored(context, graph, changePayload);
    }

    /// <summary>Creates one owned import graph whose payload links an existing or a foreign owner.</summary>
    /// <param name="context">The context tracking the existing owner.</param>
    /// <param name="populatedForeignReference">Whether the owned payload starts with an invalid foreign link.</param>
    /// <returns>The prepared bulk plan and every object whose state the rollback must preserve.</returns>
    private static OwnedGraph ArrangeOwnedGraph(
        RollbackContext context,
        bool populatedForeignReference
    )
    {
        var existingOwner = new RollbackOwner { Id = 7 };
        context.Attach(existingOwner);
        var originalForeignOwner = populatedForeignReference
            ? new RollbackOwner { Id = 9 }
            : null;

        var payload = new RollbackPayload
        {
            OwnerId = originalForeignOwner?.Id ?? existingOwner.Id,
            Owner = originalForeignOwner,
        };

        var input = new RollbackNode
        {
            Id = 1,
            Payload = payload,
        };

        payload.Root = input;
        var store = new NestedSetStore<RollbackNode, int, Guid, NestedSetNoScope>(
            context,
            context.Model.FindEntityType(typeof(RollbackNode))!,
            default,
            Guid.Empty);

        var plan = new NestedSetBulkPlan<RollbackNode, int, Guid, NestedSetNoScope>(
            store,
            [new NestedSetBranch<RollbackNode>(input)],
            new HashSet<RollbackNode>(ReferenceEqualityComparer.Instance),
            CancellationToken.None);

        var destination =
            new NestedSetPlacementResolver<RollbackNode, int, Guid, NestedSetNoScope>.Destination(1, default, 0, 0);

        plan.PrepareGeometry(destination, null, CancellationToken.None);

        return new OwnedGraph(
            existingOwner,
            originalForeignOwner,
            payload,
            input,
            payload.OwnerId,
            plan,
            destination,
            new NestedSetCallbackWrites());
    }

    /// <summary>Asserts the restored graph links, the caller-owned payload and the unchanged tracker state.</summary>
    /// <param name="context">The context of the rolled-back graph.</param>
    /// <param name="graph">The rolled-back graph.</param>
    /// <param name="changePayload">Whether the caller changed mapped application data before rollback.</param>
    private static void AssertOwnedGraphRestored(
        RollbackContext context,
        OwnedGraph graph,
        bool changePayload
    )
    {
        var payloadProperty =
            context.Model.FindEntityType(typeof(RollbackPayload))!.FindProperty(nameof(RollbackPayload.Value));

        Assert.Same(graph.Payload, graph.Input.Payload);
        Assert.Same(graph.Input, graph.Payload.Root);
        Assert.Same(graph.OriginalForeignOwner, graph.Payload.Owner);
        Assert.Equal(graph.OriginalOwnerId, graph.Payload.OwnerId);
        Assert.NotNull(payloadProperty);
        Assert.False(payloadProperty.IsShadowProperty());
        Assert.NotNull(payloadProperty.PropertyInfo!.SetMethod);
        Assert.Equal(
            changePayload
                ? "Application edit"
                : "Caller payload",
            graph.Payload.Value);

        Assert.Equal(
            EntityState.Detached,
            context.Entry(graph.Input)
                .State);

        Assert.Equal(
            EntityState.Detached,
            context.Entry(graph.Payload)
                .State);

        Assert.Equal(
            EntityState.Unchanged,
            context.Entry(graph.ExistingOwner)
                .State);

        if (graph.OriginalForeignOwner is not null)
        {
            Assert.Equal(
                EntityState.Detached,
                context.Entry(graph.OriginalForeignOwner)
                    .State);
        }

        Assert.False(context.ChangeTracker.AutoDetectChangesEnabled);
        Assert.Equal(
            ConnectionState.Closed,
            context.Database.GetDbConnection()
                .State);
    }

    /// <summary>Holds one owned import graph, its prepared plan and the state the rollback must preserve.</summary>
    /// <param name="ExistingOwner">The tracked owner of a valid graph.</param>
    /// <param name="OriginalForeignOwner">The untracked foreign owner of an invalid graph, if any.</param>
    /// <param name="Payload">The owned payload.</param>
    /// <param name="Input">The imported root.</param>
    /// <param name="OriginalOwnerId">The payload's owner key before staging.</param>
    /// <param name="Plan">The prepared bulk plan.</param>
    /// <param name="Destination">The placement of the imported root.</param>
    /// <param name="Writes">The callback write journal.</param>
    private sealed record OwnedGraph(
        RollbackOwner ExistingOwner,
        RollbackOwner? OriginalForeignOwner,
        RollbackPayload Payload,
        RollbackNode Input,
        int? OriginalOwnerId,
        NestedSetBulkPlan<RollbackNode, int, Guid, NestedSetNoScope> Plan,
        NestedSetPlacementResolver<RollbackNode, int, Guid, NestedSetNoScope>.Destination Destination,
        NestedSetCallbackWrites Writes
    );
}

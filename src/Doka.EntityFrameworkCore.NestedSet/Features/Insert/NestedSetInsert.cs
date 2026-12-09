namespace Doka.EntityFrameworkCore.NestedSet.Features.Insert;

/// <summary>Inserts one node into an exact tree under its registry lock and atomic execution boundary.</summary>
/// <typeparam name="TEntity">The mapped domain entity.</typeparam>
/// <typeparam name="TKey">The primary key type.</typeparam>
/// <typeparam name="TTreeId">The mapped tree identity type.</typeparam>
/// <typeparam name="TScope">The scope type.</typeparam>
internal sealed partial class NestedSetInsert<TEntity, TKey, TTreeId, TScope>
    where TEntity : class
    where TKey : notnull
    where TTreeId : notnull
    where TScope : notnull
{
    private readonly NestedSetMutationExecutor<TEntity, TKey, TTreeId, TScope> _executor;
    private readonly NestedSetPlacementResolver<TEntity, TKey, TTreeId, TScope> _placement;
    private readonly NestedSetStore<TEntity, TKey, TTreeId, TScope> _store;

    /// <summary>Connects the algorithm to its exact-tree store and execution boundary.</summary>
    /// <param name="store">The shared tree-bound queries and structural writes.</param>
    /// <param name="executor">The transaction and lock coordinator.</param>
    /// <param name="placement">The destination resolver shared with other mutation algorithms.</param>
    internal NestedSetInsert(
        NestedSetStore<TEntity, TKey, TTreeId, TScope> store,
        NestedSetMutationExecutor<TEntity, TKey, TTreeId, TScope> executor,
        NestedSetPlacementResolver<TEntity, TKey, TTreeId, TScope> placement
    )
    {
        _store = store;
        _executor = executor;
        _placement = placement;
    }

    /// <summary>Inserts a detached node and restores its CLR state if the write fails.</summary>
    /// <param name="entity">The new node without populated navigations.</param>
    /// <param name="anchor">The destination parent or sibling key; ignored when appending a root.</param>
    /// <param name="placement">The anchor-relative placement, or null to append a root.</param>
    /// <param name="cancellationToken">The token used for lock acquisition and all database work.</param>
    /// <param name="automatic">Whether a configured rule chooses the final sibling position.</param>
    /// <returns>A task that completes after the owned commit or caller savepoint release.</returns>
    private async Task InsertAsync(
        TEntity entity,
        TKey? anchor,
        NestedSetPlacement? placement,
        bool automatic,
        CancellationToken cancellationToken
    )
    {
        // WHY: Most of this method is the awaited operation callback, which runs as one state machine under the
        // tree lock and transaction. Its synchronous steps are separate methods; moving its awaited steps into
        // async helpers would allocate one more state machine per helper and insertion.
        ArgumentNullException.ThrowIfNull(entity);

        if (!automatic)
        {
            NestedSetOrderer<TEntity, TKey, TTreeId, TScope>.RequireManualPlacement(_store.Map.Order);
        }

        var entry = _store.Entry(entity);

        if (entry.State != EntityState.Detached)
        {
            throw new NestedSetException(NestedSetErrorCode.InvalidContext, "The inserted node must be detached.");
        }

        var insertionEntries = new List<(EntityEntry Entry, NestedSetInsertionTracking.Identity? Identity)>();
        var insertionRelationships = new List<(EntityEntry Owner, INavigationBase Navigation, object Entity)>();
        var insertionValues = new List<NestedSetInsertionValues.Snapshot>();
        var (knownTracked, original, stagedKey, hasAssignedKey) = PrepareDetachedInsertion(
            entity,
            entry,
            insertionEntries,
            insertionRelationships,
            insertionValues);

        var callbackWrites = new NestedSetCallbackWrites();

        try
        {
            await _store
                .ExecuteMutationAsync(
                    _executor,
                    async operationCancellationToken =>
                    {
                        if (placement is null
                            && await _store
                                .Nodes
                                .AnyAsync(operationCancellationToken)
                                .ConfigureAwait(false))
                        {
                            throw new NestedSetException(
                                NestedSetErrorCode.InvalidStructure,
                                "A TreeId can contain exactly one root.");
                        }

                        // WHY: A root's exact tree was proven empty under its reserved registry lock above.
                        // Existing-tree placement derives its interval from the anchor without a maximum scan.
                        const long maximum = 0;

                        // WHY: Reject overflow before shifting even when the insertion anchor itself fits. An indexed
                        // threshold probe avoids a full maximum aggregation for non-root insertions.
                        if (placement is not null
                            && await _store
                                .Nodes
                                .AnyAsync(
                                    node => EF.Property<long>(node, _store.Map.Right) > long.MaxValue - 2,
                                    operationCancellationToken)
                                .ConfigureAwait(false))
                        {
                            throw new OverflowException("The insertion exceeds the supported 64-bit coordinates.");
                        }

                        _ = checked(maximum + 2);

                        var destination = await _placement
                            .ResolveAsync(anchor, placement, maximum, knownAnchor: null, operationCancellationToken)
                            .ConfigureAwait(false);

                        // WHY: A leaf needs two adjacent coordinates; existing nodes and siblings vacate them first.
                        if (placement is not null)
                        {
                            await _store
                                .ShiftBoundsAsync(destination.Boundary, 2, operationCancellationToken)
                                .ConfigureAwait(false);
                        }

                        if (placement is not null and not NestedSetPlacement.LastChild)
                        {
                            await _store
                                .ChangeLongAsync(
                                    _store
                                        .Siblings(destination.Parent)
                                        .Where(node => EF.Property<long>(node, _store.Map.Position)
                                            >= destination.Position),
                                    _store.Map.Position,
                                    1,
                                    1,
                                    operationCancellationToken)
                                .ConfigureAwait(false);
                        }

                        var (stagedScope, stagedTreeId, stagedParent) = StageStructure(entry, destination);

                        TrackInsertionGraph(insertionEntries, callbackWrites);
                        var stagedIdentity = insertionEntries[0].Identity!;
                        IReadOnlySet<IUpdateEntry> introducedEntries;
                        IReadOnlySet<object> introducedEntities;

                        // WHY: The managed save validates the stage from its callback, and the operation repeats
                        // the same check after the save returns.
                        void RequireStaged() => RequireSavedStage(
                            entry,
                            destination,
                            stagedIdentity,
                            hasAssignedKey,
                            stagedKey,
                            stagedScope,
                            stagedTreeId,
                            stagedParent,
                            knownTracked);

                        // WHY: This one insertion already owns its transaction, lock and structural assignment.
                        // The SaveChanges integration must not interpret it as an unauthorized direct tree addition.
                        using (var managedSave = NestedSetSaveChanges.EnterManagedSave(
                            _store.Context,
                            insertionEntries.Select(candidate => candidate.Entry.Entity),
                            RequireStaged,
                            persistenceCompleted: () => RefreshIdentities(insertionEntries)))
                        {
                            var autoSavepoints = _store.Context.Database.AutoSavepointsEnabled;

                            try
                            {
                                // WHY: The mutation coordinator already owns rollback for this save. EF's additional
                                // savepoint would duplicate that protection and add commands while the lock is held.
                                _store.Context.Database.AutoSavepointsEnabled = false;
                                await _store
                                    .Context
                                    .SaveChangesAsync(operationCancellationToken)
                                    .ConfigureAwait(false);
                            }
                            finally
                            {
                                _store.Context.Database.AutoSavepointsEnabled = autoSavepoints;
                                callbackWrites.Add(managedSave.CallbackWrites);
                            }

                            introducedEntries = managedSave.PersistedEntries;
                            introducedEntities = managedSave.PersistedEntities;
                        }

                        RequireStaged();

                        NestedSetTelemetry.RecordRowsAffected(1);

                        if (automatic
                            && _store.Map.Order is not null
                            && destination.Position > 0)
                        {
                            // WHY: Automatic insertion appends initially. Position zero proves the sibling group was
                            // empty under the lock; a single node already satisfies every configured ordering rule.
                            var key = NestedSetTypedValue<TKey>.Read(entry, _store.Map.KeyProperty);
                            await new NestedSetOrderer<TEntity, TKey, TTreeId, TScope>(_store)
                                .ReorderAsync(key, operationCancellationToken)
                                .ConfigureAwait(false);

                            // WHY: Generated keys and sort values exist only after saving. The subsequent set-based
                            // move bypasses tracking, so return the node with its final persisted coordinates.
                            var saved = await _store
                                .FindAsync(key, operationCancellationToken)
                                .ConfigureAwait(false);

                            ApplySavedCoordinates(entry, saved);

                            // WHY: The move can fire update triggers or change a provider-generated version after
                            // INSERT returned its token. Returning that stale token would break a later attached save.
                            await NestedSetGeneratedConcurrency<TEntity>
                                .RefreshAsync(
                                    _store.Nodes.Where(_store.Equal(_store.Map.Key, key)),
                                    entry,
                                    operationCancellationToken)
                                .ConfigureAwait(false);
                        }

                        if (placement is not null)
                        {
                            await NestedSetTreeRegistryState
                                .TouchAsync(
                                    _store.Context,
                                    _store.LockRequest(NestedSetTreeLockMode.Existing),
                                    operationCancellationToken)
                                .ConfigureAwait(false);
                        }

                        // WHY: Application state callbacks can reject detachment. Complete this lifecycle while
                        // the transaction or caller savepoint can still roll back the INSERT and generated values.
                        callbackWrites.RecordSavedRelationships(
                            insertionEntries
                                .Where(candidate => candidate.Identity is not null)
                                .Select(candidate => candidate.Identity!),
                            introducedEntries,
                            introducedEntities);

                        DetachInsertionGraph(insertionEntries);
                    },
                    placement is null
                        ? NestedSetTreeLockMode.New
                        : NestedSetTreeLockMode.Existing,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception operationError)
        {
            var restoreErrors = RestoreFailedInsertion(
                entry,
                insertionEntries,
                insertionRelationships,
                original,
                insertionValues,
                callbackWrites);

            if (restoreErrors is not null)
            {
                throw new AggregateException(
                    "Nested-set insertion restoration failed. Discard the context.",
                    [operationError, .. restoreErrors]);
            }

            throw;
        }
    }

    /// <summary>Assigns the destination's structural values to the staged entry.</summary>
    /// <param name="entry">The detached node's entry.</param>
    /// <param name="destination">The resolved destination under the current lock.</param>
    /// <returns>The expected scope, tree identity and parent, snapshotted apart from the assigned values.</returns>
    private (TScope Scope, TTreeId TreeId, NestedSetParent<TKey> Parent) StageStructure(
        EntityEntry<TEntity> entry,
        NestedSetPlacementResolver<TEntity, TKey, TTreeId, TScope>.Destination destination
    )
    {
        var stagedScope = _store.Map.ScopeProperty is { } mappedScope
            ? NestedSetTypedValue<TScope>.Snapshot(mappedScope, _store.Scope)
            : _store.Scope;

        var stagedTreeId = NestedSetTypedValue<TTreeId>.Snapshot(_store.Map.TreeIdProperty, _store.TreeId);

        var stagedParent = destination.Parent.Snapshot(_store.Map.ParentProperty);

        // WHY: Mutable scope or parent values need separate snapshots for expected structure and
        // assignment; a callback must not mutate the expectation or the store's own scope array.
        if (_store.Map.ScopeProperty is { } scope)
        {
            NestedSetStructuralValue.Assign(entry, scope, NestedSetTypedValue<TScope>.Snapshot(scope, stagedScope));
        }

        NestedSetStructuralValue.Assign(
            entry,
            _store.Map.TreeIdProperty,
            NestedSetTypedValue<TTreeId>.Snapshot(_store.Map.TreeIdProperty, stagedTreeId));

        NestedSetStructuralValue.Assign(
            entry,
            _store.Map.ParentProperty,
            stagedParent.Snapshot(_store.Map.ParentProperty)
                .BoxedValue);

        NestedSetStructuralValue.Assign(entry, _store.Map.DepthProperty, destination.Depth);
        NestedSetStructuralValue.Assign(entry, _store.Map.PositionProperty, destination.Position);
        NestedSetStructuralValue.Assign(entry, _store.Map.LeftProperty, destination.Boundary);
        NestedSetStructuralValue.Assign(entry, _store.Map.RightProperty, checked(destination.Boundary + 1));

        return (stagedScope, stagedTreeId, stagedParent);
    }

    /// <summary>Refreshes every captured insertion identity after EF persisted the graph.</summary>
    private static void RefreshIdentities(
        List<(EntityEntry Entry, NestedSetInsertionTracking.Identity? Identity)> insertionEntries
    )
    {
        // WHY: This operation owns the stable indexed input; retain its established visit order.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (int candidateIndex = 0, candidateCount = insertionEntries.Count;
            candidateIndex < candidateCount;
            candidateIndex++)
        {
            var candidate = insertionEntries[candidateIndex];

            candidate.Identity?.Refresh();
        }
    }

    /// <summary>Returns the node with the coordinates that the reordering move persisted.</summary>
    private void ApplySavedCoordinates(
        EntityEntry<TEntity> entry,
        NestedSetNode<TKey> saved
    )
    {
        entry.Property<long>(_store.Map.LeftProperty)
            .CurrentValue = saved.Left;

        entry.Property<long>(_store.Map.RightProperty)
            .CurrentValue = saved.Right;

        entry.Property<int>(_store.Map.DepthProperty)
            .CurrentValue = saved.Depth;

        entry.Property<long>(_store.Map.PositionProperty)
            .CurrentValue = saved.Position;
    }

    /// <summary>Restores the CLR graph and the accepted callback writes after a failed insertion.</summary>
    /// <returns>The restoration failures, or null when both restorations succeeded.</returns>
    private static List<Exception>? RestoreFailedInsertion(
        EntityEntry<TEntity> entry,
        List<(EntityEntry Entry, NestedSetInsertionTracking.Identity? Identity)> insertionEntries,
        List<(EntityEntry Owner, INavigationBase Navigation, object Entity)> insertionRelationships,
        Dictionary<IProperty, object?> original,
        List<NestedSetInsertionValues.Snapshot> insertionValues,
        NestedSetCallbackWrites callbackWrites
    )
    {
        List<Exception>? restoreErrors = null;

        try
        {
            Restore(entry, insertionEntries, insertionRelationships, original, insertionValues);
        }
        catch (Exception restoreError)
        {
            (restoreErrors ??= []).Add(restoreError);
        }

        try
        {
            // WHY: EF accepted ordinary callback writes with the INSERT that the transaction rolled back.
            // Their pending state must not claim that the database still contains those rows.
            callbackWrites.Restore();
        }
        catch (Exception restoreError)
        {
            (restoreErrors ??= []).Add(restoreError);
        }

        return restoreErrors;
    }
}

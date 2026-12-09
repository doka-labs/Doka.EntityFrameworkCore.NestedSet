namespace Doka.EntityFrameworkCore.NestedSet.Features.BulkImport;

internal sealed partial class NestedSetForestInsert<TEntity, TKey, TTreeId, TScope>
    where TEntity : class
    where TKey : notnull
    where TTreeId : notnull
    where TScope : notnull
{
    /// <summary>Shares bounded payload waves across trees while preserving independent structural identities.</summary>
    /// <param name="prepared">The validated tree plans whose complete registry lock set is already held.</param>
    /// <param name="knownTracked">The immutable hierarchy identity baseline captured before import.</param>
    /// <param name="callbackWrites">The shared rollback log for every accepted application callback write.</param>
    /// <param name="cancellationToken">The token used for staging, persistence and structural finalization.</param>
    private async Task InsertPreparedAsync(
        PreparedTree[] prepared,
        HashSet<TEntity> knownTracked,
        NestedSetCallbackWrites callbackWrites,
        CancellationToken cancellationToken
    )
    {
        // WHY: The remaining lines are the awaited destination, wave-save and finalization loops of one state
        // machine; staging and wave bookkeeping are separate methods. Async helpers for the awaited loops would
        // allocate one more state machine per helper and import.
        var order = NestedSetMapping<TEntity, TKey, TScope>.For(_context, _entityType)
            .Order;

        // WHY: Write each resolved destination back to the corresponding prepared-tree slot.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (var index = 0; index < prepared.Length; index++)
        {
            var tree = prepared[index];
            var destination = await tree
                .Insertion
                .PrepareDestinationAsync(tree.Plan, default, null, cancellationToken)
                .ConfigureAwait(false);

            prepared[index] = tree with { Destination = destination };

            if (order is null)
            {
                tree.Plan.PrepareGeometry(destination, null, cancellationToken);
            }
        }

        var active = new List<PreparedTree>(Math.Min(prepared.Length, NestedSetBatch.MaximumRows));
        var expected = new HashSet<TEntity>(ReferenceEqualityComparer.Instance);
        var treeIndex = 0;
        var treeOffset = 0;
        var autoSavepoints = _context.Database.AutoSavepointsEnabled;

        try
        {
            // WHY: Every wave shares the executor's rollback boundary. Per-save EF savepoints would add commands
            // while all tree locks remain held, without making a partial forest independently recoverable.
            _context.Database.AutoSavepointsEnabled = false;

            while (treeIndex < prepared.Length)
            {
                cancellationToken.ThrowIfCancellationRequested();
                active.Clear();
                expected.Clear();
                var staged = StageWave(
                    prepared,
                    ref treeIndex,
                    ref treeOffset,
                    active,
                    expected,
                    callbackWrites,
                    cancellationToken);

                // WHY: Independent one-node trees must share payload saves too. The wave guard authorizes the
                // exact union of staged roots while each plan still verifies its own typed tree coordinates.
                IReadOnlySet<IUpdateEntry> introducedEntries;
                IReadOnlySet<object> introducedEntities;

                using (var managedSave = NestedSetSaveChanges.EnterManagedSave(
                    _context,
                    active.SelectMany(tree => tree.Plan.ManagedEntities),
                    () => RequireSavedWave(active, knownTracked, expected),
                    () => RefreshInsertionIdentities(active)))
                {
                    try
                    {
                        await _context
                            .SaveChangesAsync(cancellationToken)
                            .ConfigureAwait(false);
                    }
                    finally
                    {
                        callbackWrites.Add(managedSave.CallbackWrites);
                    }

                    introducedEntries = managedSave.PersistedEntries;
                    introducedEntities = managedSave.PersistedEntities;
                }

                CompleteWave(
                    active,
                    knownTracked,
                    expected,
                    staged,
                    callbackWrites,
                    introducedEntries,
                    introducedEntities);
            }
        }
        finally
        {
            _context.Database.AutoSavepointsEnabled = autoSavepoints;
        }

        foreach (var tree in prepared)
        {
            await tree
                .Insertion
                .FinalizePreparedAsync(tree.Plan, tree.Destination, null, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <summary>Stages the next payload wave of at most one batch across consecutive trees.</summary>
    /// <param name="prepared">The validated tree plans with resolved destinations.</param>
    /// <param name="treeIndex">The current tree, advanced past every completely staged tree.</param>
    /// <param name="treeOffset">The first unstaged node of the current tree, advanced by the staged slice.</param>
    /// <param name="active">Receives every tree that takes part in this wave.</param>
    /// <param name="expected">Receives exactly the staged entities this wave may save.</param>
    /// <param name="callbackWrites">The shared rollback log for accepted application callback writes.</param>
    /// <param name="cancellationToken">The token checked while staging.</param>
    /// <returns>The number of staged nodes.</returns>
    private static int StageWave(
        PreparedTree[] prepared,
        ref int treeIndex,
        ref int treeOffset,
        List<PreparedTree> active,
        HashSet<TEntity> expected,
        NestedSetCallbackWrites callbackWrites,
        CancellationToken cancellationToken
    )
    {
        var remaining = NestedSetBatch.MaximumRows;

        while (remaining > 0
            && treeIndex < prepared.Length)
        {
            var tree = prepared[treeIndex];
            var count = Math.Min(remaining, tree.Plan.Nodes.Count - treeOffset);
            tree.Plan.StageBatch(tree.Destination, treeOffset, count, callbackWrites, cancellationToken);
            active.Add(tree);

            // WHY: Authorize exactly the staged slice of the current tree in the shared payload wave.
            // ReSharper disable once ForCanBeConvertedToForeach
            // ReSharper disable once LoopCanBeConvertedToQuery
            for (var index = treeOffset; index < treeOffset + count; index++)
            {
                expected.Add(tree.Plan.Nodes[index].Entity);
            }

            treeOffset += count;
            remaining -= count;

            if (treeOffset == tree.Plan.Nodes.Count)
            {
                treeIndex++;
                treeOffset = 0;
            }
        }

        return NestedSetBatch.MaximumRows - remaining;
    }

    /// <summary>Refreshes the insertion identities of every tree in the saved wave.</summary>
    private static void RefreshInsertionIdentities(
        List<PreparedTree> active
    )
    {
        // WHY: Index this stable list directly without creating an enumerator or a copied buffer.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (int treeIndex = 0, treeCount = active.Count; treeIndex < treeCount; treeIndex++)
        {
            var tree = active[treeIndex];

            tree.Plan.RefreshInsertionIdentities();
        }
    }

    /// <summary>Verifies a saved wave, records it and completes the batch of every participating plan.</summary>
    /// <param name="active">The trees of the saved wave.</param>
    /// <param name="knownTracked">The immutable hierarchy identity baseline captured before import.</param>
    /// <param name="expected">The staged entities this wave was allowed to save.</param>
    /// <param name="staged">The number of nodes staged in this wave.</param>
    /// <param name="callbackWrites">The shared rollback log for accepted application callback writes.</param>
    /// <param name="introducedEntries">The entries the managed save persisted.</param>
    /// <param name="introducedEntities">The entities the managed save persisted.</param>
    private void CompleteWave(
        List<PreparedTree> active,
        HashSet<TEntity> knownTracked,
        HashSet<TEntity> expected,
        int staged,
        NestedSetCallbackWrites callbackWrites,
        IReadOnlySet<IUpdateEntry> introducedEntries,
        IReadOnlySet<object> introducedEntities
    )
    {
        RequireSavedWave(active, knownTracked, expected);
        NestedSetTelemetry.RecordRowsAffected(staged);
        NestedSetTelemetry.RecordBatch();
        callbackWrites.RecordSavedRelationships(
            active.SelectMany(tree => tree.Plan.ActiveIdentities),
            introducedEntries,
            introducedEntities);

        // WHY: Index this stable list directly without creating an enumerator or a copied buffer.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (int treeIndex = 0, treeCount = active.Count; treeIndex < treeCount; treeIndex++)
        {
            var tree = active[treeIndex];

            tree.Plan.CompleteBatch();
        }
    }

    /// <summary>Validates wave membership once and then verifies every participating plan's scalar structure.</summary>
    private void RequireSavedWave(
        IReadOnlyList<PreparedTree> active,
        HashSet<TEntity> knownTracked,
        HashSet<TEntity> expected
    )
    {
        NestedSetBulkPlan<TEntity, TKey, TTreeId, TScope>.RequireSavedMembership(
            _context,
            _entityType,
            knownTracked,
            expected);

        // WHY: Index this stable list directly without creating an enumerator or a copied buffer.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (int treeIndex4 = 0, treeCount3 = active.Count; treeIndex4 < treeCount3; treeIndex4++)
        {
            var tree = active[treeIndex4];

            tree.Plan.RequireSavedGeometry();
        }
    }
}

namespace Doka.EntityFrameworkCore.NestedSet.Features.ManagedSave;

internal static partial class NestedSetSaveChanges
{
    /// <summary>Rejects direct hierarchy edits that bypass the facade operations.</summary>
    /// <param name="context">The context whose tracked changes are checked.</param>
    /// <exception cref="NestedSetException">A tracked change writes hierarchy-owned structure.</exception>
    private static void RequireNoDirectHierarchyChanges(
        DbContext context
    )
    {
        // WHY: Detection is an application choice even for hierarchy work. A global or local detection pass
        // would also discover unrelated payload; explicit flags and notifications already identify saved triggers.
        if (context.ChangeTracker.AutoDetectChangesEnabled)
        {
            context.ChangeTracker.DetectChanges();
        }

        if (HasHierarchyChanges(context, null, allowMarkedTriggers: true))
        {
            throw new NestedSetException(
                NestedSetErrorCode.InvalidContext,
                "Use facade operations for hierarchy-owned structure. When automatic detection is disabled, "
                + "explicitly mark Parent/order edits or use tracking notifications before saving.");
        }
    }

    /// <summary>Holds every group's parent changes back from EF's own save.</summary>
    /// <param name="groups">The coordinated save groups in their established order.</param>
    private static void SuppressParentChanges(
        IReadOnlyList<NestedSetSaveGroup> groups
    )
    {
        // WHY: Index this stable list directly without creating an enumerator or a copied buffer.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (int groupIndex = 0, groupCount = groups.Count; groupIndex < groupCount; groupIndex++)
        {
            var group = groups[groupIndex];

            group.SuppressParentChanges();
        }
    }

    /// <summary>Records the suppressed parent of every guarded candidate before EF sends SQL.</summary>
    /// <param name="guardPlan">The guarded candidates of this save.</param>
    private static void CaptureSuppressedParents(
        Dictionary<IUpdateEntry, CandidatePlan> guardPlan
    )
    {
        foreach (var (entry, candidate) in guardPlan)
        {
            candidate.CaptureSuppressedParent(entry);
        }
    }

    /// <summary>Returns every group's held-back parent changes after EF's own save.</summary>
    /// <param name="groups">The coordinated save groups in their established order.</param>
    private static void RestoreParentChanges(
        IReadOnlyList<NestedSetSaveGroup> groups
    )
    {
        // WHY: This operation owns the stable indexed input; retain its established visit order.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (int groupIndex = 0, groupCount = groups.Count; groupIndex < groupCount; groupIndex++)
        {
            var group = groups[groupIndex];

            group.RestoreParentChanges();
        }
    }

    /// <summary>Restores the pre-save tracker snapshot after a failed coordinated save.</summary>
    /// <param name="snapshot">The snapshot captured before the save.</param>
    /// <param name="saveError">The original save failure.</param>
    /// <exception cref="AggregateException">The restoration failed as well.</exception>
    private static void RestoreSnapshot(
        NestedSetTrackerSnapshot snapshot,
        Exception saveError
    )
    {
        try
        {
            snapshot.Restore();
        }
        catch (Exception restoreError)
        {
            throw new AggregateException(
                "Nested-set tracker restoration failed. Discard the context.",
                saveError,
                restoreError);
        }
    }
}

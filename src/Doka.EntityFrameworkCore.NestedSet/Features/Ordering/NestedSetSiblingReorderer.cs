namespace Doka.EntityFrameworkCore.NestedSet.Features.Ordering;

/// <summary>Permutes sibling intervals in bounded batches without materializing their descendant rows.</summary>
/// <typeparam name="TEntity">The mapped hierarchy entity.</typeparam>
/// <typeparam name="TKey">The primary key type.</typeparam>
/// <typeparam name="TTreeId">The stable tree-identity type.</typeparam>
/// <typeparam name="TScope">The optional mapped scope type or the scope-free marker.</typeparam>
internal sealed partial class NestedSetSiblingReorderer<TEntity, TKey, TTreeId, TScope>
    where TEntity : class
    where TKey : notnull
    where TTreeId : notnull
    where TScope : notnull
{
    private readonly NestedSetMappedBatch<TEntity, TKey, TTreeId, TScope> _batch;
    private readonly NestedSetStore<TEntity, TKey, TTreeId, TScope> _store;
    private readonly Dictionary<(int Count, bool Mark), string> _templates = new();

    /// <summary>Uses the transaction and write lock already held by the calling mutation.</summary>
    /// <param name="store">The tree-bound store with a configured ordering rule.</param>
    internal NestedSetSiblingReorderer(
        NestedSetStore<TEntity, TKey, TTreeId, TScope> store
    )
    {
        _store = store;
        _batch = new NestedSetMappedBatch<TEntity, TKey, TTreeId, TScope>(store);
    }

    /// <summary>Restores canonical sibling order with memory proportional to direct siblings only.</summary>
    /// <param name="parent">The typed parent, or an absent value for the root group.</param>
    /// <param name="cancellationToken">The token used for planning and batched writes.</param>
    /// <returns>The coordinate ranges containing rows changed by the permutation.</returns>
    internal async Task<IReadOnlyList<NestedSetChangedInterval>> ReorderAsync(
        NestedSetParent<TKey> parent,
        CancellationToken cancellationToken
    )
    {
        var order = _store.Map.Order ?? throw new InvalidOperationException("A sibling ordering rule is required.");

        var siblings = await order
            .Apply(_store.Siblings(parent))
            .Select(_store.Map.Projection)
            .ToArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        return await ReorderAsync(siblings, cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>Applies an already resolved sibling order, including bulk-import placement plans.</summary>
    /// <param name="siblings">Every sibling in the group, in its required final order.</param>
    /// <param name="cancellationToken">The token used for planning and bounded writes.</param>
    /// <returns>The old and new ranges affected by writes; empty when the group is already ordered.</returns>
    internal async Task<IReadOnlyList<NestedSetChangedInterval>> ReorderAsync(
        IReadOnlyList<NestedSetNode<TKey>> siblings,
        CancellationToken cancellationToken
    )
    {
        if (siblings.Count == 0)
        {
            return [];
        }

        var (moved, positions, intervals) = Plan(siblings, cancellationToken);
        var stagingOffset = 0L;

        if (moved.Count > 0)
        {
            var maximumRight = await _store
                .Nodes
                .MaxAsync(_store.Property<long>(_store.Map.Right), cancellationToken)
                .ConfigureAwait(false);

            stagingOffset = StagingOffset(moved, maximumRight);
        }

        // WHY: Every moved interval is staged before any is restored. Later batches can otherwise mistake restored
        // coordinates for a different source interval. Positive staging keeps every database check valid throughout.
        await MoveIntervalsAsync(moved, mark: true, stagingOffset, cancellationToken)
            .ConfigureAwait(false);

        await MoveIntervalsAsync(moved, mark: false, stagingOffset, cancellationToken)
            .ConfigureAwait(false);

        for (var offset = 0; offset < positions.Count; offset += NestedSetBatch.MaximumRows)
        {
            var count = Math.Min(NestedSetBatch.MaximumRows, positions.Count - offset);
            var values = new NestedSetBatchParameter[count * 2];
            var sql = PositionUpdate(positions, offset, values);

            await _batch
                .ExecuteAsync(sql, values, cancellationToken)
                .ConfigureAwait(false);
        }

        return MergeIntervals(intervals);
    }

    /// <summary>Stages or restores every moved interval in bounded batches.</summary>
    /// <param name="moved">Every moved sibling root.</param>
    /// <param name="mark">Whether this pass stages the intervals instead of restoring them.</param>
    /// <param name="stagingOffset">The offset that separates staged from live coordinates.</param>
    /// <param name="cancellationToken">The token checked before each batch and used for its write.</param>
    /// <returns>A task completing after every batch of the pass is written.</returns>
    private async Task MoveIntervalsAsync(
        List<(NestedSetNode<TKey> Node, long Delta, long Position)> moved,
        bool mark,
        long stagingOffset,
        CancellationToken cancellationToken
    )
    {
        for (var offset = 0; offset < moved.Count; offset += NestedSetBatch.MaximumRows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(NestedSetBatch.MaximumRows, moved.Count - offset);
            var sql = Template(count, mark);
            var values = MovedValues(moved, offset, count, mark, stagingOffset);

            await _batch
                .ExecuteAsync(sql, values, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <summary>Classifies each sibling as moved, renumbered in place or unchanged.</summary>
    /// <param name="siblings">Every sibling in the group, in its required final order.</param>
    /// <param name="cancellationToken">The token checked once per sibling.</param>
    /// <returns>The moved roots, the in-place position changes and the affected coordinate ranges.</returns>
    private static ReorderPlan Plan(
        IReadOnlyList<NestedSetNode<TKey>> siblings,
        CancellationToken cancellationToken
    )
    {
        var next = siblings.Min(node => node.Left);
        var moved = new List<(NestedSetNode<TKey> Node, long Delta, long Position)>();
        var positions = new List<(long Left, long Position)>();
        var intervals = new List<NestedSetChangedInterval>();

        // WHY: Derive persisted sibling positions directly from the canonical sibling ordinals.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (var index = 0; index < siblings.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sibling = siblings[index];
            NestedSetGuards.RequireBounds(sibling);
            var delta = checked(next - sibling.Left);

            if (delta != 0)
            {
                moved.Add((sibling, delta, index));
                intervals.Add(new NestedSetChangedInterval(sibling.Left, sibling.Right));
                intervals.Add(new NestedSetChangedInterval(next, checked(sibling.Right + delta)));
            }
            else if (sibling.Position != index)
            {
                // WHY: Unequal subtree widths can preserve coordinates while changing the root's ordinal.
                // Descendants in this case need neither coordinate updates nor refreshed concurrency tokens.
                positions.Add((sibling.Left, index));
                intervals.Add(new NestedSetChangedInterval(sibling.Left, sibling.Left));
            }

            next = checked(next + checked(sibling.Right - sibling.Left + 1));
        }

        return new ReorderPlan(moved, positions, intervals);
    }

    /// <summary>Computes the positive offset that stages moved intervals above every live boundary.</summary>
    /// <param name="moved">The non-empty moved sibling roots.</param>
    /// <param name="maximumRight">The largest persisted right boundary of the tree.</param>
    /// <returns>The staging offset added while marking and removed while restoring.</returns>
    private static long StagingOffset(
        List<(NestedSetNode<TKey> Node, long Delta, long Position)> moved,
        long maximumRight
    )
    {
        var minimumMovedLeft = moved.Min(item => item.Node.Left);
        var maximumMovedRight = moved.Max(item => item.Node.Right);
        var stagingOffset = checked(maximumRight - minimumMovedLeft + 1);

        // WHY: Staging above every live boundary prevents later batches from selecting rows already moved.
        // Checked endpoint arithmetic fails before the first write if the persisted tree has exhausted Int64.
        _ = checked(maximumMovedRight + stagingOffset);

        return stagingOffset;
    }

    /// <summary>Binds one batch of moved intervals to the fixed-stride parameters of its template.</summary>
    /// <param name="moved">Every moved sibling root.</param>
    /// <param name="offset">The first moved root of this batch.</param>
    /// <param name="count">The number of moved roots in this batch.</param>
    /// <param name="mark">Whether this pass stages the intervals instead of restoring them.</param>
    /// <param name="stagingOffset">The offset that separates staged from live coordinates.</param>
    /// <returns>The parameters, followed by the staging offset and the right-boundary envelope.</returns>
    private NestedSetBatchParameter[] MovedValues(
        List<(NestedSetNode<TKey> Node, long Delta, long Position)> moved,
        int offset,
        int count,
        bool mark,
        long stagingOffset
    )
    {
        var stride = mark
            ? 2
            : 4;

        var values = new NestedSetBatchParameter[count * stride + 3];
        var minimumRight = long.MaxValue;
        var maximumRight = long.MinValue;

        // WHY: Align moved subtrees and their fixed-stride command parameters within the active batch.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (var index = 0; index < count; index++)
        {
            var (node, delta, position) = moved[offset + index];
            var first = mark
                ? node.Left
                : checked(node.Left + stagingOffset);

            var last = mark
                ? node.Right
                : checked(node.Right + stagingOffset);

            minimumRight = Math.Min(minimumRight, first);
            maximumRight = Math.Max(maximumRight, last);
            var suffix = index.ToString(CultureInfo.InvariantCulture);
            values[index * stride] = new NestedSetBatchParameter("a" + suffix, _store.Map.Right, first);
            values[index * stride + 1] = new NestedSetBatchParameter("b" + suffix, _store.Map.Right, last);

            if (!mark)
            {
                values[index * stride + 2] = new NestedSetBatchParameter("d" + suffix, _store.Map.Left, delta);
                values[index * stride + 3] = new NestedSetBatchParameter("p" + suffix, _store.Map.Position, position);
            }
        }

        // WHY: The envelope exposes a bounded Right-index seek even when the optimizer treats the
        // disjoint OR as a residual filter. Keeping the exact intervals leaves intervening subtrees untouched.
        values[^3] = new NestedSetBatchParameter("m", _store.Map.Left, stagingOffset);
        values[^2] = new NestedSetBatchParameter("low", _store.Map.Right, minimumRight);
        values[^1] = new NestedSetBatchParameter("high", _store.Map.Right, maximumRight);

        return values;
    }

    /// <summary>Builds one batch that renumbers siblings whose coordinates stay unchanged.</summary>
    /// <param name="positions">Every in-place position change.</param>
    /// <param name="offset">The first position change of this batch.</param>
    /// <param name="values">Receives two parameters per position change; its length sets the batch size.</param>
    /// <returns>The update statement for this batch.</returns>
    private string PositionUpdate(
        List<(long Left, long Position)> positions,
        int offset,
        NestedSetBatchParameter[] values
    )
    {
        var count = values.Length / 2;
        var left = _batch.Column(_store.Map.Left);
        var position = _batch.Column(_store.Map.Position);
        var assignments = new StringBuilder($"CASE {left}");
        var filter = new string[count];

        // WHY: Build matching position assignments, key filters and parameter slots from each batch ordinal.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (var index = 0; index < count; index++)
        {
            var item = positions[offset + index];
            var suffix = index.ToString(CultureInfo.InvariantCulture);
            var leftName = "l" + suffix;
            var positionName = "p" + suffix;
            values[index * 2] = new NestedSetBatchParameter(leftName, _store.Map.Left, item.Left);
            values[index * 2 + 1] = new NestedSetBatchParameter(positionName, _store.Map.Position, item.Position);
            assignments.Append(
                CultureInfo.InvariantCulture,
                $" WHEN {_batch.Parameter(leftName)} THEN {_batch.Parameter(positionName)}");

            filter[index] = _batch.Parameter(leftName);
        }

        assignments.Append(CultureInfo.InvariantCulture, $" ELSE {position} END");

        return $"UPDATE {_batch.Table} SET {position} = {assignments}"
            + $" WHERE {_batch.IdentityPredicate}"
            + $" AND {left} IN ({string.Join(", ", filter)})";
    }

    /// <summary>Coalesces overlapping effects while preserving gaps occupied by unchanged subtrees.</summary>
    private static List<NestedSetChangedInterval> MergeIntervals(
        List<NestedSetChangedInterval> intervals
    )
    {
        if (intervals.Count == 0)
        {
            return [];
        }

        intervals.Sort((first, second) => first.First.CompareTo(second.First));
        var merged = new List<NestedSetChangedInterval>();
        var current = intervals[0];

        // WHY: Merge the ordered suffix against the already initialized first interval.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (var index = 1; index < intervals.Count; index++)
        {
            var next = intervals[index];
            if (current.Last == long.MaxValue
                || next.First <= checked(current.Last + 1))
            {
                current = new NestedSetChangedInterval(current.First, Math.Max(current.Last, next.Last));
            }
            else
            {
                merged.Add(current);
                current = next;
            }
        }

        merged.Add(current);

        return merged;
    }

    /// <summary>Separates moved sibling roots from in-place renumbering before any write.</summary>
    /// <param name="Moved">The roots whose intervals shift, with their coordinate delta and final position.</param>
    /// <param name="Positions">The roots that keep their coordinates but change their position.</param>
    /// <param name="Intervals">The old and new coordinate ranges affected by both kinds of change.</param>
    private readonly record struct ReorderPlan(
        List<(NestedSetNode<TKey> Node, long Delta, long Position)> Moved,
        List<(long Left, long Position)> Positions,
        List<NestedSetChangedInterval> Intervals
    );
}

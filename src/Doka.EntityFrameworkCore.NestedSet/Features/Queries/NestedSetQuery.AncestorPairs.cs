namespace Doka.EntityFrameworkCore.NestedSet.Features.Queries;

internal sealed partial class NestedSetQuery<TEntity>
{
    /// <summary>Matches sources to independent nonleaf coordinates before rehydrating mapped ancestors.</summary>
    private IQueryable<TResult> SelectIndependentAncestorPairs<TResult>(
        Expression<Func<TEntity, bool>> selected,
        Expression<Func<TEntity, TEntity, int, TResult>> projection
    )
    {
        if (_capabilities.CompletedSourceMethod is null)
        {
            return SelectOwnerFirstAncestorPairs(selected, projection);
        }

        if (SelectBoundedIndependentAncestorPairs(selected, projection) is { } bounded)
        {
            return bounded;
        }

        var node = Expression.Parameter(typeof(TEntity), "node");
        var nonLeaf = Expression.Lambda<Func<TEntity, bool>>(NonLeafBounds(node), node);

        var keyName = _descriptor.NodeKey.Name;
        var treeName = _descriptor.TreeId.Name;
        var leftName = _descriptor.Left.Name;
        var rightName = _descriptor.Right.Name;

        // WHY: Fence only structural columns. A full entity DISTINCT also demanded unrelated payload
        // columns and could materialize large application values merely to test four scalar roles.
        var coordinates = _nodes
            .Where(nonLeaf)
            .Select(entity => new AncestorCoordinates
            {
                Key = EF.Property<object>(entity, keyName),
                Tree = EF.Property<object>(entity, treeName),
                Left = EF.Property<long>(entity, leftName),
                Right = EF.Property<long>(entity, rightName),
            })
            .Distinct();

        // WHY: Embed this owned expression rather than capturing its IQueryable. A captured query
        // correctly invalidates source-wide visibility proof because a caller could hide filter modifiers.
        var collection = Expression.Lambda<Func<TEntity, IEnumerable<AncestorCoordinates>>>(
            coordinates.Expression,
            Expression.Parameter(typeof(TEntity), "source"));

        var ranges = _nodes
            .Where(selected)
            .SelectMany(
                collection,
                (source, coordinate) => new AncestorCoordinatePair
                {
                    Source = source,
                    Coordinate = coordinate,
                });

        var onPath = CoordinatePairOnPath();
        Expression<Func<TEntity, object>> key = entity => EF.Property<object>(entity, keyName);

        // WHY: Keep coordinates independent until their range matches. Joining mapped owners earlier
        // let Doka reorder their full population before the nonleaf fence. This final identity join
        // restores actual mapped aliases and collection identifiers without deduplicating caller values.
        var pairs = ranges
            .Where(onPath)
            .Join(
                _nodes,
                pair => pair.Coordinate.Key,
                key,
                (pair, related) => new
                {
                    pair.Source,
                    Related = related,
                });

        // WHY: Structural upper/lower roles reverse for an upward relation; caller arguments do not.
        return ProjectPairs(pairs, pair => pair.Related, pair => pair.Source, UpwardProjection(projection));
    }

    /// <summary>Builds the strict containment test between a source and an independent coordinate.</summary>
    /// <returns>A predicate over source and coordinate pairs, including tree identity outside a bound tree.</returns>
    private Expression<Func<AncestorCoordinatePair, bool>> CoordinatePairOnPath()
    {
        var occurrence = Expression.Parameter(typeof(AncestorCoordinatePair), "pair");
        var sourceNode = Expression.Property(occurrence, nameof(AncestorCoordinatePair.Source));
        var ancestorCoordinates = Expression.Property(occurrence, nameof(AncestorCoordinatePair.Coordinate));
        var containment = ContainedBounds(
            Expression.Property(ancestorCoordinates, nameof(AncestorCoordinates.Left)),
            Expression.Property(ancestorCoordinates, nameof(AncestorCoordinates.Right)),
            Bound(sourceNode, _descriptor.Left),
            Bound(sourceNode, _descriptor.Right),
            includeSelf: false);

        if (!_treeBound)
        {
            containment = Expression.AndAlso(
                Expression.Equal(
                    Expression.Property(ancestorCoordinates, nameof(AncestorCoordinates.Tree)),
                    NestedSetExpressions.Property(sourceNode, _descriptor.TreeId.Resolve(_entityType), typeof(object))),
                containment);
        }

        return Expression.Lambda<Func<AncestorCoordinatePair, bool>>(containment, occurrence);
    }

    /// <summary>Swaps the caller projection's source and ancestor parameters for an upward relation.</summary>
    /// <typeparam name="TResult">The caller's projected source and ancestor result.</typeparam>
    /// <param name="projection">The caller projection over source, ancestor and distance.</param>
    /// <returns>The same projection with its first two parameters in structural upper/lower order.</returns>
    private static Expression<Func<TEntity, TEntity, int, TResult>> UpwardProjection<TResult>(
        Expression<Func<TEntity, TEntity, int, TResult>> projection
    )
    {
        var source = Expression.Parameter(typeof(TEntity), "source");
        var ancestor = Expression.Parameter(typeof(TEntity), "ancestor");
        var distance = Expression.Parameter(typeof(int), "distance");

        return Expression.Lambda<Func<TEntity, TEntity, int, TResult>>(
            NestedSetQueryExpressions.Inline(projection, source, ancestor, distance),
            ancestor,
            source,
            distance);
    }
}

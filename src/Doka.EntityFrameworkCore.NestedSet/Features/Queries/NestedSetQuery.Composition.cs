namespace Doka.EntityFrameworkCore.NestedSet.Features.Queries;

internal sealed partial class NestedSetQuery<TEntity>
{
    // WHY: Each cached method is closed over TEntity as well as the result type, so every closed query type
    // keeps its own cache.
    // ReSharper disable once StaticMemberInGenericType
    private static readonly ConditionalWeakTable<Type, MethodInfo> s_selectManyMethods = new();

    // WHY: Name-based Expression.Call repeatedly scans Queryable's generic overloads during warm
    // report construction. These templates retain only exact public method metadata, never query state.
    private static readonly MethodInfo s_where = NestedSetQueryTemplates.MethodOf(
        (Expression<Func<IQueryable<TEntity>, IQueryable<TEntity>>>)(nodes => nodes.Where(node => true)));

    private static readonly MethodInfo s_union = NestedSetQueryTemplates.MethodOf(
        (Expression<Func<IQueryable<TEntity>, IQueryable<TEntity>, IQueryable<TEntity>>>)((first, second)
            => first.Union(second)));

    private static readonly MethodInfo s_orderByDepth = NestedSetQueryTemplates.MethodOf(
        (Expression<Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>>)(nodes
            => nodes.OrderByDescending(node => 0)));

    private static readonly MethodInfo s_orderByLeft = NestedSetQueryTemplates.MethodOf(
        (Expression<Func<IQueryable<TEntity>, IOrderedQueryable<TEntity>>>)
        (nodes => nodes.OrderByDescending(node => 0L)));

    private static readonly MethodInfo s_selectDecision = NestedSetQueryTemplates.MethodOf(
        (Expression<Func<IQueryable<TEntity>, IQueryable<long>>>)(nodes => nodes.Select(node => 0L)));

    private IQueryable<NestedSetQueryEdge<TEntity>>? _edges;

    /// <summary>Gets the presentation view without adding ordering to relational composition.</summary>
    internal IQueryable<TEntity> OrderedNodes => _nodes.OrderBy(Left());

    /// <summary>Projects selected anchors and inclusive descendants using mapped structural distance.</summary>
    internal IQueryable<TResult> SelectSubtrees<TResult>(
        Expression<Func<TEntity, bool>> anchors,
        Expression<Func<TEntity, TEntity, int, TResult>> projection
    )
    {
        ArgumentNullException.ThrowIfNull(anchors);

        return Composed(SelectPairs(anchors, projection, ancestors: false, includeSelf: true));
    }

    /// <summary>Projects selected nodes with their strict visible ancestors.</summary>
    internal IQueryable<TResult> SelectAncestors<TResult>(
        Expression<Func<TEntity, bool>> nodes,
        Expression<Func<TEntity, TEntity, int, TResult>> projection
    )
    {
        ArgumentNullException.ThrowIfNull(nodes);

        return Composed(SelectPairs(nodes, projection, ancestors: true, includeSelf: false));
    }

    /// <summary>Projects selected nodes with their visible ancestors and themselves.</summary>
    internal IQueryable<TResult> SelectAncestorsOrSelf<TResult>(
        Expression<Func<TEntity, bool>> nodes,
        Expression<Func<TEntity, TEntity, int, TResult>> projection
    )
    {
        ArgumentNullException.ThrowIfNull(nodes);

        return Composed(SelectPairs(nodes, projection, ancestors: true, includeSelf: true));
    }

    /// <summary>Composes EF-expanded sources without inserting another deferred strategy marker.</summary>
    internal IQueryable<TResult> SelectNormalizedAncestors<TResult>(
        Expression<Func<TEntity, bool>> nodes,
        Expression<Func<TEntity, TEntity, int, TResult>> projection,
        bool includeSelf
    )
    {
        ArgumentNullException.ThrowIfNull(nodes);

        return SelectPairs(nodes, projection, ancestors: true, includeSelf, normalized: true);
    }

    /// <summary>
    ///     Builds a range join with correlations confined to the inner Where for portable JOIN translation.
    /// </summary>
    private IQueryable<TResult> SelectPairs<TResult>(
        Expression<Func<TEntity, bool>> selected,
        Expression<Func<TEntity, TEntity, int, TResult>> projection,
        bool ancestors,
        bool includeSelf,
        bool normalized = false
    )
    {
        ArgumentNullException.ThrowIfNull(projection);
        RequireScope();

        if (!normalized
            && ancestors
            && _descriptor.AncestorIndexProperty is not null
            && (_capabilities.CompletedSourceMethod is null || _capabilities.OrderedJoinMethod is null))
        {
            NestedSetQueryDiagnostics.AncestorIndexWithoutReader(_context);
        }

        if (ancestors && TrySelectIndexedAncestorPairs(selected, projection, includeSelf, out var indexed))
        {
            return indexed;
        }

        if (!normalized
            && ancestors
            && NestedSetQuerySelection.UsesQueryOperators(selected))
        {
            // WHY: Captured fact queries and ordinary DbSet getters are not safe construction-time
            // evidence. EF expands them at terminal execution; choose the indexed or fallback plan only then.
            return NestedSetDeferredQuery.CreateAncestors(
                _nodes,
                _unboundNodes,
                selected,
                projection,
                _entityType.Name,
                _treeBound,
                includeSelf);
        }

        if (ancestors
            && !includeSelf
            && _capabilities.UsesIndependentAncestorOwners)
        {
            return SelectIndependentAncestorPairs(selected, projection);
        }

        // WHY: A relational selection must remain decorrelatable through a later direction change.
        // Materializing its UNION before an outer target filter expanded a million-node pivot per origin.
        if (!ancestors
            && !NestedSetQuerySelection.UsesQueryOperators(selected))
        {
            var strategy = _capabilities.ResolveSubtreeQueryStrategy(_context);

            if (strategy == NestedSetSubtreeQueryStrategy.RelatedFirstUnion)
            {
                return SelectRelatedFirstSubtreePairs(selected, projection);
            }

            if (strategy == NestedSetSubtreeQueryStrategy.SelectedKeyUnion)
            {
                return SelectSelectedKeySubtreePairs(selected, projection);
            }
        }

        // WHY: Upward pairs must remain available for pivot decorrelation in a later downward leg.
        // Materializing their selected-key boundary made mixed queries rescan a large ancestor range.
        var selectedNodes = ancestors
            ? SelectedSources(selected)
            : SelectedAnchors(selected);

        return SelectRangePairs(selectedNodes, projection, ancestors, includeSelf);
    }

    /// <summary>Adds the adapter's composition tag to one public composition result.</summary>
    private IQueryable<TResult> Composed<TResult>(
            IQueryable<TResult> query
        )

        // WHY: Endpoint provenance already treats EF tags as row-preserving, and EF collects tags from
        // nested sources. Adapters without a command policy keep their generated SQL unchanged.
        => _capabilities.TagsCompositionQueries
            ? query.TagWith(NestedSetCompositionTag.Text)
            : query;
}

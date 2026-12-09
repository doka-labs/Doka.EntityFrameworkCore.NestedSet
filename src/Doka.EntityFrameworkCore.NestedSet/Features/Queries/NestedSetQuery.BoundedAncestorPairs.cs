namespace Doka.EntityFrameworkCore.NestedSet.Features.Queries;

internal sealed partial class NestedSetQuery<TEntity>
{
    /// <summary>Bounds independent candidates by one completed source without requiring a generated index.</summary>
    /// <typeparam name="TResult">The caller's projected source and ancestor result.</typeparam>
    /// <param name="selected">The source predicate whose independent relation must be completed once.</param>
    /// <param name="projection">The caller projection over exact mapped source and ancestor aliases.</param>
    /// <returns>
    /// The deferred bounded query, or null when correlation or adapter primitives require the portable path.
    /// </returns>
    private IQueryable<TResult>? SelectBoundedIndependentAncestorPairs<TResult>(
        Expression<Func<TEntity, bool>> selected,
        Expression<Func<TEntity, TEntity, int, TResult>> projection
    )
    {
        // WHY: A relational pivot must remain available to a later direction change. Adapters without
        // source completion keep the portable query instead of evaluating a volatile source twice.
        if (NestedSetQuerySelection.RequiresAncestorDecorrelation(selected, _entityType.Model, out var factSelection)
            || _capabilities.CompletedSourceMethod is null
            || _capabilities.OrderedJoinMethod is null)
        {
            return null;
        }

        // WHY: This path can be added after EF has extracted query parameters. Literal mapped names
        // and exact numeric members remain SQL projection roles; name closures would become deferred
        // client EF.Property calls that the provider correctly refuses to materialize as source columns.
        var coordinates = IndependentAncestorCoordinates();

        // WHY: Complete only structural identity and interval roles. Payload is restored through the visible
        // mapped root after matching, so a broad source never materializes unrelated application columns.
        var sources = _nodes
            .Where(selected)
            .Select(coordinates);

        if (factSelection)
        {
            // WHY: An independent fact EXISTS still needs its own completed query block. Otherwise,
            // MariaDB can merge the selection into the recursive anchor and scan every hierarchy node.
            // These roles include the complete scope-local unique identity, so no source is lost.
            sources = sources.Distinct();
        }

        var sourceParameter = Expression.Parameter(typeof(IQueryable<AncestorCoordinates>), "selectedSources");
        var sharedSources = _nodes.Provider.CreateQuery<AncestorCoordinates>(sourceParameter);
        var envelopes = AncestorEnvelopes(sharedSources);
        var node = Expression.Parameter(typeof(TEntity), "node");
        var nonLeaf = Expression.Lambda<Func<TEntity, bool>>(NonLeafBounds(node), node);

        // WHY: Constant library prefixes made MariaDB scan every owner before applying the selected
        // interval. Keep model visibility filters, but derive all partition points from the source so
        // the existing Right index can range-check each envelope without a generated nonleaf column.
        var owners = _unboundNodes
            .Where(nonLeaf)
            .Select(coordinates);

        var candidateCoordinates = CandidateCoordinates(envelopes, owners);
        var keys = MatchedKeyPairs(sharedSources, candidateCoordinates);

        // WHY: MySQL pulls nested EXISTS joins into one optimizer search and loses their hydration
        // dependencies. Complete matched identities there; MariaDB does not need this extra boundary,
        // which exhausted its sample container during branched chains. Neither path deduplicates pairs.
        var completeMatches = _capabilities.RequiresCompletedAncestorMatches(_context);
        var matchParameter = Expression.Parameter(typeof(IQueryable<AncestorIndexKeyPair>), "matchedAncestors");
        var sharedMatches = completeMatches
            ? _nodes.Provider.CreateQuery<AncestorIndexKeyPair>(matchParameter)
            : keys;

        var pairs = HydrateBoundedPairs(sharedMatches);
        var result = ProjectPairs(pairs, pair => pair.Related, pair => pair.Source, projection, ancestors: true);
        var completed = result;

        if (completeMatches)
        {
            var hydrate = Expression.Lambda<Func<IQueryable<AncestorIndexKeyPair>, IQueryable<TResult>>>(
                result.Expression,
                matchParameter);

            if (!_capabilities.TryBindSource(keys, hydrate, out completed))
            {
                return null;
            }
        }

        var compose = Expression.Lambda<Func<IQueryable<AncestorCoordinates>, IQueryable<TResult>>>(
            completed.Expression,
            sourceParameter);

        return _capabilities.TryBindSource(sources, compose, out var bound)
            ? bound
            : null;
    }

    /// <summary>Builds flat mapped structural roles without property-name closures or unmapped null columns.</summary>
    /// <returns>A context-free selector whose markers carry literal names from the exact finalized mapping.</returns>
    private Expression<Func<TEntity, AncestorCoordinates>> IndependentAncestorCoordinates()
    {
        var entity = Expression.Parameter(typeof(TEntity), "entity");
        var bindings = new List<MemberBinding>(5)
        {
            BindIndependentAncestorCoordinate(
                entity,
                nameof(AncestorCoordinates.Key),
                _descriptor.NodeKey,
                typeof(object)),
            BindIndependentAncestorCoordinate(
                entity,
                nameof(AncestorCoordinates.Tree),
                _descriptor.TreeId,
                typeof(object)),
            BindIndependentAncestorCoordinate(entity, nameof(AncestorCoordinates.Left), _descriptor.Left),
            BindIndependentAncestorCoordinate(entity, nameof(AncestorCoordinates.Right), _descriptor.Right),
        };

        // WHY: A scopeless model has no mapped partition column. Omitting this binding also avoids
        // introducing an object/null relational projection into the completed structural source.
        if (_descriptor.Scope is { } scope)
        {
            bindings.Add(
                BindIndependentAncestorCoordinate(entity, nameof(AncestorCoordinates.Scope), scope, typeof(object)));
        }

        return Expression.Lambda<Func<TEntity, AncestorCoordinates>>(
            Expression.MemberInit(Expression.New(typeof(AncestorCoordinates)), bindings),
            entity);
    }

    /// <summary>
    /// Uses native identity markers and exact numeric members through the shared mapped-access primitive.
    /// </summary>
    private MemberAssignment BindIndependentAncestorCoordinate(
        ParameterExpression entity,
        string member,
        NestedSetPropertyDescriptor descriptor,
        Type? markerType = null
    )
    {
        var property = descriptor.Resolve(_entityType);
        var value = markerType is not null
            ? NestedSetExpressions.Property(entity, property, markerType)
            : NestedSetExpressions.QueryProperty(entity, property);

        return Expression.Bind(typeof(AncestorCoordinates).GetProperty(member)!, value);
    }

    /// <summary>Summarizes the selected sources per tree, and per mapped scope, by their interval envelope.</summary>
    /// <param name="sharedSources">The completed structural sources.</param>
    /// <returns>The largest Left and smallest Right of each source group.</returns>
    private IQueryable<AncestorEnvelope> AncestorEnvelopes(
        IQueryable<AncestorCoordinates> sharedSources
    ) => _descriptor.Scope is null
        ? sharedSources
            .GroupBy(source => source.Tree)
            .Select(group => new AncestorEnvelope
            {
                Tree = group.Key,
                MaxLeft = group.Max(source => source.Left),
                MinRight = group.Min(source => source.Right),
            })
        : sharedSources
            .GroupBy(source => new
            {
                source.Scope,
                source.Tree,
            })
            .Select(group => new AncestorEnvelope
            {
                Scope = group.Key.Scope,
                Tree = group.Key.Tree,
                MaxLeft = group.Max(source => source.Left),
                MinRight = group.Min(source => source.Right),
            });

    /// <summary>Selects the distinct nonleaf owners whose interval can contain a source of their envelope.</summary>
    /// <param name="envelopes">The source envelopes per tree and scope.</param>
    /// <param name="owners">The nonleaf owner coordinates.</param>
    /// <returns>The candidate owner coordinates.</returns>
    private IQueryable<AncestorCoordinates> CandidateCoordinates(
        IQueryable<AncestorEnvelope> envelopes,
        IQueryable<AncestorCoordinates> owners
    )
    {
        var candidates = envelopes
            .Join(
                owners,
                envelope => true,
                owner => true,
                (envelope, owner) => new
                {
                    Envelope = envelope,
                    Owner = owner,
                })
            .Where(pair => NestedSetNativePointRange<object>.Contains(pair.Owner.Tree, pair.Envelope.Tree)
                && pair.Owner.Left < pair.Envelope.MaxLeft
                && pair.Owner.Right > pair.Envelope.MinRight);

        if (_descriptor.Scope is not null)
        {
            candidates = candidates.Where(pair => NestedSetNativePointRange<object?>.Contains(
                pair.Owner.Scope,
                pair.Envelope.Scope));
        }

        return candidates
            .Select(pair => pair.Owner)
            .Distinct();
    }

    /// <summary>Pairs each source with every candidate owner that strictly contains it.</summary>
    /// <param name="sharedSources">The completed structural sources.</param>
    /// <param name="candidateCoordinates">The candidate owner coordinates.</param>
    /// <returns>The source and ancestor key of every matched occurrence.</returns>
    private static IQueryable<AncestorIndexKeyPair> MatchedKeyPairs(
        IQueryable<AncestorCoordinates> sharedSources,
        IQueryable<AncestorCoordinates> candidateCoordinates
    )
    {
        // WHY: The envelope is necessary, not sufficient. Keep all four original interval checks per
        // occurrence; grouping by tree also makes an empty source produce no candidates without sentinels.
        return sharedSources
            .Join(
                candidateCoordinates,
                source => source.Tree,
                owner => owner.Tree,
                (source, owner) => new
                {
                    Source = source,
                    Owner = owner,
                })
            .Where(pair => pair.Owner.Left < pair.Source.Left
                && pair.Owner.Right > pair.Source.Right
                && pair.Source.Left < pair.Owner.Right
                && pair.Source.Right > pair.Owner.Left)
            .Select(pair => new AncestorIndexKeyPair
            {
                Source = pair.Source.Key,
                Related = pair.Owner.Key,
            });
    }

    /// <summary>Hydrates the matched source and ancestor identities into their exact mapped aliases.</summary>
    /// <param name="sharedMatches">The matched key pairs, completed or inline.</param>
    /// <returns>The mapped pairs, restricted to exact visible containment.</returns>
    /// <exception cref="NotSupportedException">The adapter lacks the ordered-join primitive.</exception>
    private IQueryable<AncestorIndexMappedPair> HydrateBoundedPairs(
        IQueryable<AncestorIndexKeyPair> sharedMatches
    )
    {
        var entity = Expression.Parameter(typeof(TEntity), "entity");
        var key = Expression.Lambda<Func<TEntity, object>>(
            NestedSetExpressions.Property(entity, _descriptor.NodeKey.Resolve(_entityType), typeof(object)),
            entity);

        var sourceNodes = sharedMatches.Join(
            _nodes,
            pair => pair.Source,
            key,
            (pair, source) => new
            {
                Source = source,
                pair.Related,
            });

        // WHY: Matching has completed before owner payload is read. Direct only this hydration edge;
        // the source identity lookup remains an ordinary join and can keep its native access plan.
        if (!_capabilities.TryOrderedJoin(
            sourceNodes,
            _nodes,
            pair => pair.Related,
            key,
            (pair, related) => new AncestorIndexMappedPair
            {
                Source = pair.Source,
                Related = related,
            },
            out var pairs))
        {
            throw new NotSupportedException(
                "The bounded ancestor owner hydration requires the selected adapter's ordered-join primitive.");
        }

        // WHY: Exact mapped aliases retain their original visibility, identity and complete containment
        // after late payload hydration. The source binder shares selection across envelope and matching.
        return WhereIndexedMappedAncestorContainment(
            pairs,
            pair => pair.Source,
            pair => pair.Related,
            includeSelf: false);
    }
}

namespace Doka.EntityFrameworkCore.NestedSet.Features.Queries;

internal static partial class NestedSetQueryEndpoint
{
    /// <summary>Traces an endpoint without copying a completed source into each lexical reference.</summary>
    /// <remarks>
    /// One instance serves one endpoint resolution. Its lexical environment and caches change while the cursor
    /// peels operators, so it is a class rather than a mutable struct whose copies would split that state.
    /// </remarks>
    private sealed partial class EndpointResolver
    {
        private readonly Expression _boundSource;
        private readonly MethodInfo? _orderedJoinMethod;
        private readonly MethodInfo? _sourceBindingMethod;

        private SourceBinding? _bindings;
        private Dictionary<(MethodCallExpression Call, SourceBinding? Parent), SourceBinding>? _sourceBindings;
        private SourceStability? _stability;

        /// <summary>
        /// Retains the exact visible source and validated provider operators for lexical resolution.
        /// </summary>
        /// <param name="boundSource">The operation's exact visible hierarchy expression.</param>
        /// <param name="sourceBindingMethod">The verified provider operator, or null for the portable path.</param>
        /// <param name="orderedJoinMethod">The verified public inner-join operator, or null when unavailable.</param>
        internal EndpointResolver(
            Expression boundSource,
            MethodInfo? sourceBindingMethod,
            MethodInfo? orderedJoinMethod
        )
        {
            _boundSource = boundSource;
            _sourceBindingMethod = sourceBindingMethod;
            _orderedJoinMethod = orderedJoinMethod;
        }

        /// <summary>
        /// Follows only the selected projection and verified lexical bindings to an actual entity root.
        /// </summary>
        internal Resolution? Resolve(
            Expression source,
            ParameterExpression row,
            Expression endpoint,
            bool visible = false
        )
        {
            // WHY: The cursor shares one lexical environment while peeling operators; recursion would grow with
            // ordinary query depth and require separate copies of that environment at every operator.
            while (true)
            {
                source = NestedSetQueryExpressions.Unwrap(source);
                endpoint = NestedSetQueryExpressions.Unwrap(endpoint);
                visible |= ReferenceEquals(source, _boundSource) && ReferenceEquals(endpoint, row);

                if (source is ParameterExpression parameter)
                {
                    return ResolveParameter(parameter, row, endpoint, visible);
                }

                if (source is EntityQueryRootExpression root)
                {
                    return ReferenceEquals(endpoint, row)
                        ? new Resolution(root.EntityType, visible)
                        : null;
                }

                if (source is ConstantExpression or MemberExpression
                    && ReadCapture(source) is IQueryable captured)
                {
                    // WHY: Ordinary SelectMany captures an IQueryable in a closure field, including our own
                    // single-anchor queries. Inspect its expression metadata without evaluating application getters.
                    var expression = captured.Expression;

                    if (ReferenceEquals(source, expression))
                    {
                        return null;
                    }

                    source = expression;
                    continue;
                }

                if (source is not MethodCallExpression call
                    || call.Arguments.Count == 0)
                {
                    return null;
                }

                if (NestedSetDeferredQuery.IsMarker(call))
                {
                    if (!NestedSetDeferredQuery.IsAncestorMarker(call))
                    {
                        // WHY: Deferred filters preserve every projected row alias of their exact source.
                        source = call.Arguments[2];
                        continue;
                    }

                    return ResolveAncestorMarker(call, row, endpoint, visible);
                }

                if (IsValidatedProviderMethod(call, _sourceBindingMethod))
                {
                    return ResolveSourceBinding(call, row, endpoint, visible);
                }

                // WHY: This exact configured public operator preserves ordinary inner-join aliases.
                // Private provider markers and same-name application methods are not provenance contracts.
                if (IsValidatedProviderMethod(call, _orderedJoinMethod))
                {
                    return ResolveJoin(call, row, endpoint, visible);
                }

                if (call.Method.DeclaringType == typeof(Queryable))
                {
                    if (!AdvanceQueryable(call, ref source, ref row, ref endpoint, visible, out var result))
                    {
                        return result;
                    }

                    continue;
                }

                // WHY: Tracking, filter and relational query tags preserve the entity shape. Do not inspect every
                // root: a second named mapping may be legitimate payload while the selected endpoint belongs here.
                if (call.Method.DeclaringType == typeof(EntityFrameworkQueryableExtensions)
                    || call.Method.DeclaringType == typeof(RelationalQueryableExtensions))
                {
                    source = call.Arguments[0];
                    continue;
                }

                return null;
            }
        }

        /// <summary>Resolves a lexical binder parameter through the input of its innermost matching binding.</summary>
        private Resolution? ResolveParameter(
            ParameterExpression parameter,
            ParameterExpression row,
            Expression endpoint,
            bool visible
        )
        {
            for (var binding = _bindings; binding is not null; binding = binding.Parent)
            {
                if (!ReferenceEquals(binding.Parameter, parameter))
                {
                    continue;
                }

                var stability = _stability ??= new SourceStability();
                var cacheable = binding.CanReuse(stability) && stability.Allows(endpoint);

                if (cacheable && binding.TryGet(row, endpoint, visible, out var cached))
                {
                    return cached;
                }

                var current = _bindings;
                _bindings = binding.Parent;

                try
                {
                    // WHY: The input is outside the compose lambda's scope. Restoring its parent
                    // environment also handles nested lambdas that reuse a ParameterExpression instance.
                    var result = Resolve(binding.Source, row, endpoint, visible);

                    if (cacheable)
                    {
                        binding.Set(row, endpoint, visible, result);
                    }

                    return result;
                }
                finally
                {
                    _bindings = current;
                }
            }

            return null;
        }

        /// <summary>Resolves an ancestor-pair marker through the hierarchy source of its selected endpoint.</summary>
        private Resolution? ResolveAncestorMarker(
            MethodCallExpression call,
            ParameterExpression row,
            Expression endpoint,
            bool visible
        )
        {
            var projection = Lambda(call.Arguments[3]);
            var selected = Substitute(row, endpoint, projection.Body);

            // WHY: Both ancestor endpoints are hydrated from this exact visible hierarchy root,
            // regardless of the later fact-selection strategy. Captured facts never supply an endpoint.
            for (var index = 0; index < 2; index++)
            {
                if (NestedSetQueryExpressions.References(selected, projection.Parameters[index]))
                {
                    return Resolve(call.Arguments[0], projection.Parameters[index], selected, visible);
                }
            }

            return null;
        }

        /// <summary>Resolves the compose body of the verified provider operator within its lexical binding.</summary>
        private Resolution? ResolveSourceBinding(
            MethodCallExpression call,
            ParameterExpression row,
            Expression endpoint,
            bool visible
        )
        {
            var compose = Lambda(call.Arguments[1]);
            var previous = _bindings;
            _sourceBindings ??=
                new Dictionary<(MethodCallExpression, SourceBinding?), SourceBinding>(SourceBindingComparer.Instance);

            var key = (call, previous);

            if (!_sourceBindings.TryGetValue(key, out var binding))
            {
                binding = new SourceBinding(compose.Parameters[0], call.Arguments[0], previous);
                _sourceBindings.Add(key, binding);
            }

            // WHY: Different endpoint members can revisit the same binder through separate set
            // branches. Reuse that exact lexical scope so its per-endpoint results survive the
            // revisit; recreating every inner scope would expand a compact shared-source DAG.
            _bindings = binding;

            try
            {
                // WHY: A binder parameter denotes its completed original input, not an unrelated query
                // variable. Keep this association lexical so nested bindings cannot leak into other legs.
                return Resolve(compose.Body, row, endpoint, visible);
            }
            finally
            {
                _bindings = previous;
            }
        }

        /// <summary>Applies one standard queryable operator to the cursor or resolves it to a final result.</summary>
        /// <param name="call">The standard queryable operator call.</param>
        /// <param name="source">The cursor source, replaced when the operator passes its endpoint through.</param>
        /// <param name="row">The cursor row parameter, replaced by a projection's input parameter.</param>
        /// <param name="endpoint">The cursor endpoint, replaced by the projected alias.</param>
        /// <param name="visible">Whether the endpoint already proved the exact visible source.</param>
        /// <param name="result">The final resolution when the operator does not advance the cursor.</param>
        /// <returns><see langword="true" /> when the cursor advanced and the walk continues.</returns>
        private bool AdvanceQueryable(
            MethodCallExpression call,
            ref Expression source,
            ref ParameterExpression row,
            ref Expression endpoint,
            bool visible,
            out Resolution? result
        )
        {
            result = null;

            switch (call.Method.Name)
            {
                case nameof(Queryable.Select):
                    {
                        var projection = Lambda(call.Arguments[1]);
                        var selected = Substitute(row, endpoint, projection.Body);

                        source = call.Arguments[0];
                        row = projection.Parameters[0];
                        endpoint = selected;

                        return true;
                    }
                case nameof(Queryable.Join):
                case nameof(Queryable.GroupJoin):
                case nameof(Queryable.LeftJoin):
                case nameof(Queryable.RightJoin):
                    {
                        result = ResolveJoin(call, row, endpoint, visible);

                        return false;
                    }
                case nameof(Queryable.SelectMany) when call.Arguments.Count == 2:
                    {
                        var collection = Lambda(call.Arguments[1]);

                        source = collection.Body;

                        return true;
                    }
                case nameof(Queryable.SelectMany) when call.Arguments.Count == 3:
                    {
                        return AdvanceSelectMany(call, ref source, ref row, ref endpoint, visible, out result);
                    }
                case nameof(Queryable.Concat):
                case nameof(Queryable.Union):
                case nameof(Queryable.Intersect):
                case nameof(Queryable.Except):
                    {
                        result = ResolveSetOperation(call, row, endpoint, visible);

                        return false;
                    }
                case nameof(Queryable.OfType):
                    {
                        result = ResolveOfType(call, row, endpoint, visible);

                        return false;
                    }
                case nameof(Queryable.DefaultIfEmpty):
                    {
                        result = Resolve(call.Arguments[0], row, endpoint, visible) is { } resolved
                            ? resolved with { IsVisible = false }
                            : null;

                        return false;
                    }
                case nameof(Queryable.Cast):
                case nameof(Queryable.Where):
                case nameof(Queryable.OrderBy):
                case nameof(Queryable.OrderByDescending):
                case nameof(Queryable.ThenBy):
                case nameof(Queryable.ThenByDescending):
                case nameof(Queryable.Skip):
                case nameof(Queryable.Take):
                case nameof(Queryable.Distinct):
                case nameof(Queryable.AsQueryable):
                    source = call.Arguments[0];

                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Follows a result-selector SelectMany into the leg that supplies the selected endpoint.</summary>
        /// <param name="call">The three-argument SelectMany call.</param>
        /// <param name="source">The cursor source, replaced by the collection when the inner leg supplies it.</param>
        /// <param name="row">The cursor row parameter, replaced by the result selector's inner parameter.</param>
        /// <param name="endpoint">The cursor endpoint, replaced by the selected alias.</param>
        /// <param name="visible">Whether the endpoint already proved the exact visible source.</param>
        /// <param name="result">The outer leg's resolution when the outer leg supplies the endpoint.</param>
        /// <returns><see langword="true" /> when the cursor advanced into the collection.</returns>
        private bool AdvanceSelectMany(
            MethodCallExpression call,
            ref Expression source,
            ref ParameterExpression row,
            ref Expression endpoint,
            bool visible,
            out Resolution? result
        )
        {
            result = null;
            var collection = Lambda(call.Arguments[1]);
            var projection = Lambda(call.Arguments[2]);
            var selected = Substitute(row, endpoint, projection.Body);

            // WHY: The result selector identifies its actual source binding. An inner endpoint
            // must not walk an unrelated outer projection chain or inspect its captured query.
            if (NestedSetQueryExpressions.References(selected, projection.Parameters[0])
                && Resolve(call.Arguments[0], projection.Parameters[0], selected, visible) is { } outer)
            {
                result = outer;

                return false;
            }

            if (!NestedSetQueryExpressions.References(selected, projection.Parameters[1]))
            {
                return false;
            }

            source = collection.Body;
            row = projection.Parameters[1];
            endpoint = selected;

            return true;
        }
    }
}

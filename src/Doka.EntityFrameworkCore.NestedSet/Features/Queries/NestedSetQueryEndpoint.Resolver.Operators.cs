namespace Doka.EntityFrameworkCore.NestedSet.Features.Queries;

internal static partial class NestedSetQueryEndpoint
{
    private sealed partial class EndpointResolver
    {
        /// <summary>Requires both legs of a set operator to select the same mapped alias.</summary>
        private Resolution? ResolveSetOperation(
            MethodCallExpression call,
            ParameterExpression row,
            Expression endpoint,
            bool visible
        )
        {
            var left = Resolve(call.Arguments[0], row, endpoint, visible);
            var right = Resolve(call.Arguments[1], row, endpoint, visible);

            return left is { } leftResult
                && right is { } rightResult
                && ReferenceEquals(leftResult.EntityType, rightResult.EntityType)
                    ? leftResult with { IsVisible = leftResult.IsVisible && rightResult.IsVisible }
                    : null;
        }

        /// <summary>Narrows a resolved base alias to the concrete mapping requested by OfType.</summary>
        private Resolution? ResolveOfType(
            MethodCallExpression call,
            ParameterExpression row,
            Expression endpoint,
            bool visible
        )
        {
            var actual = Resolve(call.Arguments[0], row, endpoint, visible);
            var narrowed = actual?.EntityType.Model.FindEntityType(
                call
                    .Method
                    .GetGenericArguments()[0]);

            // WHY: OfType narrows a base query to a concrete TPC hierarchy; passing the base
            // metadata through would reject the same mapped alias accepted by Set<Derived>().
            return actual is { } resolved && narrowed is not null && resolved.EntityType.IsAssignableFrom(narrowed)
                ? resolved with { EntityType = narrowed }
                : actual;
        }

        /// <summary>
        /// Resolves one five-argument join projection while preserving optional-side membership rules.
        /// </summary>
        private Resolution? ResolveJoin(
            MethodCallExpression call,
            ParameterExpression row,
            Expression endpoint,
            bool visible
        )
        {
            // WHY: Comparer overloads have a sixth argument after the result selector. A CLR comparer
            // cannot define this relational endpoint; reject it instead of casting it as a lambda.
            if (call.Arguments.Count != 5)
            {
                return null;
            }

            var projection = Lambda(call.Arguments[4]);
            var selected = Substitute(row, endpoint, projection.Body);
            var outer = NestedSetQueryExpressions.References(selected, projection.Parameters[0])
                ? Resolve(call.Arguments[0], projection.Parameters[0], selected, visible)
                : null;

            // WHY: Only ordinary outer joins synthesize null aliases. The verified provider operator
            // is an inner join and retains the same real-endpoint visibility as ordinary Join.
            if (outer is { } outerResult)
            {
                return call.Method.DeclaringType == typeof(Queryable) && call.Method.Name == nameof(Queryable.RightJoin)
                    ? outerResult with { IsVisible = false }
                    : outerResult;
            }

            var inner = NestedSetQueryExpressions.References(selected, projection.Parameters[1])
                ? Resolve(call.Arguments[1], projection.Parameters[1], selected, visible)
                : null;

            return inner is { } innerResult
                && call.Method.DeclaringType == typeof(Queryable)
                && call.Method.Name == nameof(Queryable.LeftJoin)
                    ? innerResult with { IsVisible = false }
                    : inner;
        }
    }
}

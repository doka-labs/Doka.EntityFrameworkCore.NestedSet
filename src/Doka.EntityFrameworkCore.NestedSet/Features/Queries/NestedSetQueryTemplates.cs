namespace Doka.EntityFrameworkCore.NestedSet.Features.Queries;

/// <summary>Holds query expression nodes and library members that do not depend on the mapped entity type.</summary>
/// <remarks>
///     These validated nodes have no free caller alias, model, query root or request value. Every closed query type
///     shares them, which avoids boxed Int64 constants and library-member discovery in every path proof.
/// </remarks>
internal static class NestedSetQueryTemplates
{
    /// <summary>Gets the open SelectMany overload with collection and result selectors.</summary>
    internal static readonly MethodInfo SelectManyDefinition = typeof(Queryable)
        .GetMethods(BindingFlags.Public | BindingFlags.Static)
        .Single(method => method.Name == nameof(Queryable.SelectMany)
            && method.GetParameters()
                .Length
            == 3
            && method
                .GetParameters()[1]
                .ParameterType
                .GenericTypeArguments[0].GenericTypeArguments
                .Length
            == 2);

    /// <summary>Gets the first-or-default reader of an ancestor decision relation.</summary>
    internal static readonly MethodInfo FirstDecision = MethodOf(
        (Expression<Func<IQueryable<long>, long>>)(decisions => decisions.FirstOrDefault()));

    /// <summary>Gets the first-or-default reader of a path failure relation.</summary>
    internal static readonly MethodInfo FirstPathFailure = MethodOf(
        (Expression<Func<IQueryable<long?>, long?>>)(failures => failures.FirstOrDefault()));

    /// <summary>Gets the maximum reader of a nullable coordinate relation.</summary>
    internal static readonly MethodInfo MaximumNullableCoordinate = MethodOf(
        (Expression<Func<IQueryable<long?>, long?>>)(coordinates => coordinates.Max()));

    /// <summary>Gets the positive adaptive partition width of a maximum visible Int64 boundary.</summary>
    internal static readonly Expression<Func<long, long>> CoordinateBlockWidth =
        maximum => (long)Math.Floor(Math.Sqrt(maximum)) + 1L;

    /// <summary>Gets the exact block start of a coordinate without adding a width near the Int64 boundary.</summary>
    internal static readonly Expression<Func<long, long, long>> CoordinateBlockStart =
        (left, width) => left - left % width;

    /// <summary>Gets the distance marker of an invalid path.</summary>
    internal static readonly ConstantExpression InvalidPath = Expression.Constant(-1L);

    /// <summary>Gets the zero path distance.</summary>
    internal static readonly ConstantExpression ZeroDistance = Expression.Constant(0L);

    /// <summary>Gets the distance of one direct edge.</summary>
    internal static readonly ConstantExpression OneEdge = Expression.Constant(1L);

    /// <summary>Gets the distance of two direct edges.</summary>
    internal static readonly ConstantExpression TwoEdges = Expression.Constant(2L);

    /// <summary>Reads an exact standard LINQ method from a typed template without compiling it.</summary>
    /// <param name="template">A lambda whose body is the call of the required method.</param>
    /// <returns>The called method.</returns>
    internal static MethodInfo MethodOf(
        LambdaExpression template
    ) => ((MethodCallExpression)template.Body).Method;
}

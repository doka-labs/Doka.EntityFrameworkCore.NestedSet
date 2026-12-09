namespace Doka.EntityFrameworkCore.NestedSet.Features.Queries;

internal sealed partial class NestedSetQuery<TEntity>
{
    private static readonly PropertyInfo s_edgeParent =
        typeof(NestedSetQueryEdge<TEntity>).GetProperty(nameof(NestedSetQueryEdge<>.Parent))!;

    private static readonly PropertyInfo s_edgeChild =
        typeof(NestedSetQueryEdge<TEntity>).GetProperty(nameof(NestedSetQueryEdge<>.Child))!;

    /// <summary>Owns a closed direct-edge projection, whose aliases cannot capture an enclosing path.</summary>
    private static readonly Expression<Func<TEntity, TEntity, NestedSetQueryEdge<TEntity>>> s_edgeProjection =
        (principal, dependent) => new NestedSetQueryEdge<TEntity>
        {
            Parent = principal,
            Child = dependent,
        };
}

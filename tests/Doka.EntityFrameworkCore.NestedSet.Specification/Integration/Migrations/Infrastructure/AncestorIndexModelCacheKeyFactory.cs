namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Separates enabled, ordinary, and application-owned migration models.</summary>
[UsedImplicitly]
public sealed class AncestorIndexModelCacheKeyFactory : IModelCacheKeyFactory
{
    /// <inheritdoc />
    public object Create(
        DbContext context,
        bool designTime
    )
    {
        var model = (AncestorIndexContext)context;

        return (context.GetType(), model.Enabled, model.Schema, model.AdoptIndex, model.SplitStructure, designTime);
    }
}

namespace Doka.EntityFrameworkCore.NestedSet.Mapping;

internal static partial class NestedSetModelValidator
{
    /// <summary>Rejects complex properties on the owned types of a hierarchy entity.</summary>
    /// <param name="entity">The finalized hierarchy entity.</param>
    /// <exception cref="InvalidOperationException">An owned type of the hierarchy declares a complex property.</exception>
    private static void RejectOwnedComplexProperties(
        IConventionEntityType entity
    )
    {
        var pending = new Stack<IConventionEntityType>(entity.GetDerivedTypesInclusive());

        while (pending.TryPop(out var owner))
        {
            foreach (var navigation in owner.GetDeclaredNavigations())
            {
                if (!navigation.ForeignKey.IsOwnership
                    || navigation.IsOnDependent)
                {
                    continue;
                }

                var owned = navigation.TargetEntityType;

                // WHY: EF Core 10 queried complex properties of owned types, EF Core 11 throws while it compiles
                // every query of such an entity. EF Core 12 adds the support (dotnet/efcore#33170), so reject the
                // model before the first hierarchy operation instead of failing inside a query.
                if (owned
                        .GetComplexProperties()
                        .FirstOrDefault() is { } complex)
                {
                    throw new InvalidOperationException(
                        $"Nested-set entity '{entity.DisplayName()}' owns '{owned.DisplayName()}' with the complex "
                        + $"property '{complex.Name}'. EF Core 11 cannot query complex properties of owned types, "
                        + "which EF Core 10 could; see https://github.com/dotnet/efcore/issues/33170. Map the value "
                        + "as properties of the owned type or as a complex property of the hierarchy entity.");
                }

                pending.Push(owned);
            }
        }
    }
}

namespace Doka.EntityFrameworkCore.NestedSet.Mapping;

internal sealed partial class NestedSetMapping<TEntity, TKey, TScope>
    where TEntity : class
    where TKey : notnull
    where TScope : notnull
{
    /// <summary>Rejects entity shapes whose table or query semantics could hide rows from structural updates.</summary>
    /// <exception cref="InvalidOperationException">The entity does not map to one independent table.</exception>
    private void ValidateTable()
    {
        if (EntityType.IsOwned()
            || EntityType.IsMappedToJson()
            || EntityType.GetViewName() is not null)
        {
            throw new InvalidOperationException(
                "Nested sets require a directly queryable table entity with an independent relational identity.");
        }

        if (EntityType.GetMappingStrategy() == RelationalAnnotationNames.TpcMappingStrategy
            && EntityType
                .GetDerivedTypes()
                .Any())
        {
            throw new InvalidOperationException(
                "A polymorphic TPC hierarchy spans multiple concrete tables. Configure each concrete node type "
                + "as an independent nested-set hierarchy.");
        }
    }

    /// <summary>Requires the mapped NodeKey and Scope types to match the operation's type arguments.</summary>
    /// <exception cref="InvalidOperationException">A mapped type differs from its type argument.</exception>
    private void ValidateBindings()
    {
        var scopeProperty = ScopeProperty;

        if (KeyProperty.ClrType != typeof(TKey))
        {
            throw new InvalidOperationException("The nested-set NodeKey must match TKey.");
        }

        if (scopeProperty is null)
        {
            if (typeof(TScope) != typeof(NestedSetNoScope))
            {
                throw new InvalidOperationException(
                    "A scopeless nested set requires the internal scopeless operation binding.");
            }
        }
        else if (scopeProperty.ClrType != typeof(TScope)
            || scopeProperty.IsNullable)
        {
            throw new InvalidOperationException("The nested-set scope must be required and match TScope.");
        }
    }

    /// <summary>Rejects relational constraints that the structural update protocol cannot keep valid.</summary>
    /// <param name="parentProperty">The mapped Parent property.</param>
    /// <exception cref="InvalidOperationException">A cascade or unique structural constraint is configured.</exception>
    private void ValidateUpdateProtocol(
        IProperty parentProperty
    )
    {
        // WHY: Deletion explicitly promotes or detaches children; cascades would bypass that ordered protocol.
        if (EntityType
            .GetForeignKeys()
            .Any(foreignKey => foreignKey.PrincipalEntityType == EntityType
                && foreignKey.Properties.Contains(parentProperty)
                && foreignKey.DeleteBehavior is DeleteBehavior.Cascade or DeleteBehavior.ClientCascade))
        {
            throw new InvalidOperationException("Nested-set self references must not cascade deletes.");
        }

        // WHY: Set updates temporarily overlap positions or stage negative bounds before restoring a valid forest.
        if (EntityType
                .GetIndexes()
                .Any(index => index.IsUnique
                    && index.Properties.Any(member => member is IProperty property && IsMutableStructure(property)))
            || EntityType
                .GetKeys()
                .Any(candidate => candidate.Properties.Any(IsMutableStructure)))
        {
            throw new InvalidOperationException("Unique nested-set structural indexes and keys are unsupported.");
        }
    }

    /// <summary>Checks whether CLR equality of a property's values matches the database comparison exactly.</summary>
    /// <param name="property">The mapped key or scope property.</param>
    /// <returns>Whether an unconverted integral or Guid value uses the provider's unchanged key comparer.</returns>
    private static bool HasNativeEquality(
        IProperty property
    )
    {
        var type = property.ClrType;
        var native = type == typeof(int)
            || type == typeof(long)
            || type == typeof(short)
            || type == typeof(byte)
            || type == typeof(uint)
            || type == typeof(ulong)
            || type == typeof(ushort)
            || type == typeof(sbyte)
            || type == typeof(Guid);

        return native
            && property.GetTypeMapping()
                .Converter is null
            && ReferenceEquals(
                property.GetKeyValueComparer(),
                property.GetTypeMapping()
                    .KeyComparer);
    }

    /// <summary>Identifies properties whose intermediate values cannot participate in unique indexes or keys.</summary>
    /// <param name="property">The indexed or keyed property to inspect.</param>
    /// <returns>Whether a structural operation can update this property.</returns>
    private bool IsMutableStructure(
        IProperty property
    ) => property.Name == Left
        || property.Name == Right
        || property.Name == Depth
        || property.Name == TreeId
        || property.Name == Parent
        || property.Name == Position;
}

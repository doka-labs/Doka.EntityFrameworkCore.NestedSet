namespace Doka.EntityFrameworkCore.NestedSet.Execution;

/// <summary>Closes the native EF complex-entry operations needed to recover collection topology.</summary>
/// <remarks>
///     Bindings retain framework metadata only. No model, context, entity or collection is cached here.
///     Restoration uses EF's state and ordinal methods; it never writes private state flags or lane storage.
/// </remarks>
internal static partial class NestedSetComplexEntryAccess
{
    private static readonly Bindings s_bindings = new();

    /// <summary>Gets the exact native owner of an existing public scalar or complex member entry.</summary>
    /// <param name="entry">The public member whose containing entity or complex element is retained.</param>
    /// <returns>The existing native InternalEntryBase instance, without creating a tracking identity.</returns>
    internal static object Owner(
        MemberEntry entry
    ) => s_bindings.ReadOwner(entry);

    /// <summary>Creates a public complex collection entry on its exact retained native owner.</summary>
    /// <param name="owner">The native containing entity or complex collection element.</param>
    /// <param name="property">The collection metadata belonging to that owner.</param>
    /// <returns>A public member wrapper without changing the native owner's identity.</returns>
    /// <remarks>The caller must suspend automatic detection before constructing EF collection wrappers.</remarks>
    internal static ComplexCollectionEntry Collection(
        object owner,
        IComplexProperty property
    ) => s_bindings.CreateCollectionEntry(owner, property);

    /// <summary>Reads an existing native scalar even when a raw-null reference hides its current CLR path.</summary>
    /// <param name="owner">The retained complex element identity.</param>
    /// <param name="property">The exact flattened scalar metadata belonging to that native element.</param>
    /// <returns>A wrapper exposing independent original values and modification intent.</returns>
    internal static PropertyEntry Property(
        object owner,
        IProperty property
    ) => s_bindings.CreatePropertyEntry(owner, property);

    /// <summary>Observes cached current or original slots without traversing a possibly shortened CLR graph.</summary>
    /// <param name="owner">The native containing entity or complex collection element.</param>
    /// <param name="property">The complex collection whose native ordinal list is read.</param>
    /// <param name="original">Whether to read original entries rather than current entries.</param>
    /// <returns>The existing cached list, or an empty immutable list when that lane was never initialized.</returns>
    /// <remarks>Read-only observation: callers must not mutate the returned list or its ordinal slots.</remarks>
    internal static IList Entries(
        object owner,
        IComplexProperty property,
        bool original
    )
    {
        var result = s_bindings.ReadEntries(owner, property, original);

        if (result is null)
        {
            return Array.Empty<object>();
        }

        if (result is not IList entries)
        {
            throw new InvalidOperationException(
                "EF Core's complex collection entry reader no longer returns an observable IList backing store.");
        }

        return entries;
    }

    /// <summary>Reads one retained element's current or original ordinal through EF's native property.</summary>
    /// <param name="native">The exact native complex element identity.</param>
    /// <param name="original">Whether to read the original ordinal instead of the current ordinal.</param>
    /// <returns>The ordinal, including EF's legitimate absent-lane sentinel of minus one.</returns>
    internal static int Ordinal(
        object native,
        bool original
    ) => s_bindings.ReadOrdinal(native, original);

    /// <summary>Reads the current ordinal path of a native entry through all of its containing elements.</summary>
    /// <param name="native">The native entity or complex element identity.</param>
    /// <returns>A copied path, empty for an entity and possibly containing minus-one sentinels.</returns>
    internal static int[] Ordinals(
        object native
    ) => s_bindings
        .ReadOrdinals(native)
        .ToArray();

    /// <summary>Restores an ordinal through EF's own collision and state validation.</summary>
    /// <param name="native">The exact native complex element identity.</param>
    /// <param name="ordinal">The captured ordinal, including minus one for an absent lane.</param>
    /// <param name="original">Whether to restore the original ordinal rather than the current ordinal.</param>
    internal static void SetOrdinal(
        object native,
        int ordinal,
        bool original
    ) => s_bindings.WriteOrdinal(native, ordinal, original);

    /// <summary>Reads the native entity or complex element's state without invoking a public state setter.</summary>
    /// <param name="native">The retained native entry.</param>
    /// <returns>The state currently held by EF.</returns>
    internal static EntityState State(
        object native
    ) => s_bindings.ReadState(native);

    /// <summary>Uses EF's native transition without acceptance or blanket scalar Modified marking.</summary>
    /// <param name="native">The retained native entry.</param>
    /// <param name="state">The captured state restored through EF's normal transition method.</param>
    internal static void SetState(
        object native,
        EntityState state
    )
    {
        if (s_bindings.ReadState(native) != state)
        {
            s_bindings.WriteState(native, state);
        }
    }

    /// <summary>Restores exact lane lengths through EF's own complex collection capacity operation.</summary>
    /// <param name="owner">The native containing entity or complex element.</param>
    /// <param name="property">The complex collection whose native entries have been restored.</param>
    /// <param name="current">The captured current-entry count.</param>
    /// <param name="original">The captured original-entry count.</param>
    internal static void Capacity(
        object owner,
        IComplexProperty property,
        int current,
        int original
    ) => s_bindings.RestoreCapacity(owner, property, current, original);

    /// <summary>Reads a complex original value using EF's native owner and original-value semantics.</summary>
    /// <param name="owner">The retained native containing entry.</param>
    /// <param name="property">The complex metadata whose original value is retained.</param>
    /// <returns>The native original value, which can legitimately be null.</returns>
    internal static object? Original(
        object owner,
        IComplexProperty property
    ) => s_bindings.ReadOriginal(owner, property);

    /// <summary>Restores a complex original through EF's comparer snapshot writer without detection.</summary>
    /// <param name="owner">The retained native containing entry.</param>
    /// <param name="property">The complex metadata whose original buffer is restored.</param>
    /// <param name="value">The captured independent original value.</param>
    internal static void RestoreOriginal(
        object owner,
        IComplexProperty property,
        object? value
    ) => NestedSetComplexOriginalValue.Restore(owner, property, value);

    /// <summary>Restores a collection's aggregate flag without recursively changing its element states.</summary>
    /// <param name="owner">The native containing entity or complex element.</param>
    /// <param name="property">The complex collection whose captured flag is restored.</param>
    /// <param name="modified">The captured aggregate modification flag.</param>
    internal static void SetModified(
        object owner,
        IComplexProperty property,
        bool modified
    ) => s_bindings.WriteModified(owner, property, modified);

    /// <summary>Gets EF's mapped CLR setter, including containing-entity copyback for complex structs.</summary>
    /// <param name="property">The captured complex container metadata.</param>
    /// <returns>The model-owned setter without creating an alternate reflection-based access strategy.</returns>
    internal static IClrPropertySetter Setter(
        IPropertyBase property
    ) => s_bindings.ReadSetter(property);

    /// <summary>Creates staging storage through EF's mapped indexed collection factory.</summary>
    /// <param name="property">The complex collection metadata selecting its configured CLR collection shape.</param>
    /// <param name="capacity">The staging capacity required for retained native ordinals.</param>
    /// <returns>The mapped collection instance created by EF's own accessor.</returns>
    internal static IList CreateCollection(
        IComplexProperty property,
        int capacity
    ) => s_bindings.CreateMappedCollection(property, capacity);

    /// <summary>Requires the native type from the same loaded EF assembly as its public update interface.</summary>
    private static Type RequireType(
        Assembly assembly,
        string name
    ) => assembly.GetType($"Microsoft.EntityFrameworkCore.ChangeTracking.Internal.{name}")
        ?? throw new InvalidOperationException($"EF Core does not expose the expected native type '{name}'.");

    /// <summary>Requires the exact invariant infrastructure interface implemented by a public entry wrapper.</summary>
    private static Type RequireInfrastructure(
        Type wrapper,
        Type native
    )
    {
        var infrastructure = typeof(IInfrastructure<>).MakeGenericType(native);

        if (!infrastructure.IsAssignableFrom(wrapper))
        {
            throw new InvalidOperationException(
                $"EF Core's '{wrapper.Name}' does not expose the expected IInfrastructure<{native.Name}> contract.");
        }

        return infrastructure;
    }

    /// <summary>Requires a public instance signature before generating any native delegate adaptation.</summary>
    private static MethodInfo RequireMethod(
        Type owner,
        string name,
        Type result,
        Type[] parameters
    )
    {
        var method = owner.GetMethod(name, BindingFlags.Instance | BindingFlags.Public, null, parameters, null);

        if (method is null
            || method.IsStatic
            || method.ContainsGenericParameters
            || method.ReturnType != result)
        {
            throw new InvalidOperationException(
                $"EF Core's '{owner.Name}.{name}' signature is incompatible with complex topology recovery.");
        }

        return method;
    }

    /// <summary>Requires the exact framework entry constructor without selecting another overload.</summary>
    private static ConstructorInfo RequireConstructor(
        Type owner,
        Type[] parameters
    ) => owner.GetConstructor(BindingFlags.Instance | BindingFlags.Public, null, parameters, null)
        ?? throw new InvalidOperationException(
            $"EF Core does not expose the expected '{owner.Name}' constructor for complex topology recovery.");
}

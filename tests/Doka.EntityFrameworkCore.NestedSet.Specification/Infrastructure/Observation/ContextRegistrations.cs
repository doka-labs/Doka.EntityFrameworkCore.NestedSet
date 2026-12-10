namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Reads EF's own reference registrations of an object without creating an entry.</summary>
internal static class ContextRegistrations
{
    /// <summary>Gets whether the context's state manager registers the object under any mapped type.</summary>
    /// <param name="context">The context whose registrations are read.</param>
    /// <param name="entity">The object whose registration is read; a detached reference counts as registered.</param>
    internal static bool IsRegistered(
        DbContext context,
        object entity
    )
    {
        var contract = NestedSetInsertionContract.Instance;
        var manager = StateManager(context);
        var type = entity.GetType();

        return context
            .Model
            .GetEntityTypes()
            .Any(entityType => entityType.ClrType == type
                && contract.FindTrackedEntry(manager, entity, entityType) is not null);
    }

    /// <summary>Resolves the context's state manager by name, as the library's insertion contract does.</summary>
    private static object StateManager(
        DbContext context
    )
    {
        // WHY: EF1001 rejects a static reference to this internal service; the library binds it the same way.
        var service = typeof(DbContext).Assembly.GetType(
            "Microsoft.EntityFrameworkCore.ChangeTracking.Internal.IStateManager",
            throwOnError: true)!;

        return context
            .GetInfrastructure()
            .GetRequiredService(service);
    }
}

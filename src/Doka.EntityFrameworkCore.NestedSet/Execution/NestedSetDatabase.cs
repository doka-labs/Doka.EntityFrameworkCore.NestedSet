namespace Doka.EntityFrameworkCore.NestedSet.Execution;

/// <summary>Validates hierarchy saves at Entity Framework Core's persistence boundary.</summary>
/// <remarks>
///     For each persistence attempt, EF passes its exact write set to <see cref="IDatabase" /> after SavingChanges
///     callbacks and optional final change detection, before the first command. Guards observe it without detecting
///     additional changes or altering the prepared write set. Queries do not use this boundary. The provider's own
///     database service performs every operation, so its save behavior is kept.
/// </remarks>
internal sealed class NestedSetDatabase : IDatabase
{
    private readonly ICurrentDbContext _currentContext;
    private readonly IDatabase _provider;

    /// <summary>Creates the guard around the database service the provider registered.</summary>
    /// <param name="provider">The provider's own database service.</param>
    /// <param name="currentContext">The context whose managed insertion state is checked before persistence.</param>
    internal NestedSetDatabase(
        IDatabase provider,
        ICurrentDbContext currentContext
    )
    {
        _provider = provider;
        _currentContext = currentContext;
    }

    /// <inheritdoc />
    public int SaveChanges(
        IList<IUpdateEntry> entries
    )
    {
        NestedSetSaveChanges.ValidateManagedPersistence(_currentContext.Context, entries);
        var completion = NestedSetSaveChanges.PersistenceCompletion(_currentContext.Context, entries);
        var result = _provider.SaveChanges(entries);
        completion.Insertion?.Invoke();
        completion.Save?.Invoke();

        return result;
    }

    /// <inheritdoc />
    public Task<int> SaveChangesAsync(
        IList<IUpdateEntry> entries,
        CancellationToken cancellationToken = default
    )
    {
        NestedSetSaveChanges.ValidateManagedPersistence(_currentContext.Context, entries);
        var completion = NestedSetSaveChanges.PersistenceCompletion(_currentContext.Context, entries);

        return completion is (null, null)
            ? _provider.SaveChangesAsync(entries, cancellationToken)
            : CompleteManagedAsync(entries, completion, cancellationToken);
    }

    /// <inheritdoc />
    public Func<QueryContext, TResult> CompileQuery<TResult>(
        Expression query,
        bool async
    ) => _provider.CompileQuery<TResult>(query, async);

    /// <inheritdoc />
    [Experimental("EF9100")]
    public Expression<Func<QueryContext, TResult>> CompileQueryExpression<TResult>(
        Expression query,
        bool async
    ) => _provider.CompileQueryExpression<TResult>(query, async);

    /// <summary>Records persisted identities and relationships before EF acceptance and SavedChanges.</summary>
    /// <param name="entries">The exact validated provider write set.</param>
    /// <param name="completion">The active identity and relationship callbacks.</param>
    /// <param name="cancellationToken">The caller's provider-operation cancellation token.</param>
    /// <returns>The provider's unchanged affected-entry count.</returns>
    private async Task<int> CompleteManagedAsync(
        IList<IUpdateEntry> entries,
        (Action? Insertion, Action? Save) completion,
        CancellationToken cancellationToken
    )
    {
        // WHY: Store-generated identities exist when the provider's service returns; EF acceptance and
        // SavedChanges happen afterward. Record only identities and relationships proven at this boundary.
        var result = await _provider
            .SaveChangesAsync(entries, cancellationToken)
            .ConfigureAwait(false);

        completion.Insertion?.Invoke();
        completion.Save?.Invoke();

        return result;
    }
}

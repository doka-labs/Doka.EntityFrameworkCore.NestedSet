namespace Doka.EntityFrameworkCore.NestedSet;

/// <summary>Provides the standard hierarchy entry point on an existing EF Core context.</summary>
[PublicAPI]
public static class NestedSetDbContextExtensions
{
    /// <summary>
    /// Exposes hierarchy access and coordinated saves on a caller-owned context.
    /// </summary>
    /// <param name="context">The caller-owned context.</param>
    extension(
        DbContext context
    )
    {
        /// <summary>Saves application changes and atomically coordinates tracked hierarchy changes.</summary>
        /// <param name="acceptAllChangesOnSuccess">
        /// Whether to accept tracked changes after the complete boundary succeeds.
        /// </param>
        /// <param name="saveChanges">
        ///     A delegate that invokes the application's base <c>SaveChangesAsync(false, token)</c> implementation.
        /// </param>
        /// <param name="cancellationToken">The token used for locking, persistence, and structural updates.</param>
        /// <returns>
        /// The saved-entry count reported by Entity Framework Core, excluding structural set updates.
        /// </returns>
        /// <remarks>
        /// Preserves <see cref="ChangeTracker.AutoDetectChangesEnabled" /> for payload and coordinated hierarchy saves.
        /// With automatic detection disabled, explicitly record Parent and configured-order changes through EF entry
        /// APIs, notifications, or an application detection pass. Unrecorded hierarchy changes are rejected by
        /// read-only guards; unrelated unmarked snapshot-tracked payload is not discovered by this method.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The context or save delegate is null.</exception>
        /// <exception cref="NestedSetException">
        /// The save boundary is recursive or hierarchy work is invalid.
        /// </exception>
        public Task<int> SaveNestedSetChangesAsync(
            bool acceptAllChangesOnSuccess,
            [InstantHandle(RequireAwait = true)] Func<CancellationToken, Task<int>> saveChanges,
            CancellationToken cancellationToken
        ) => NestedSetSaveChanges.ExecuteAsync(context, acceptAllChangesOnSuccess, saveChanges, cancellationToken);

        /// <summary>Saves application changes synchronously when no asynchronous hierarchy work is required.</summary>
        /// <param name="acceptAllChangesOnSuccess">Whether to accept tracked changes after the save succeeds.</param>
        /// <param name="saveChanges">A delegate that invokes the application's base <c>SaveChanges(false)</c>.</param>
        /// <returns>The saved-entry count reported by Entity Framework Core.</returns>
        /// <remarks>
        ///     The caller's automatic detection setting is preserved. Read-only guards reject hierarchy work without
        ///     detecting unrelated application payload.
        /// </remarks>
        /// <exception cref="ArgumentNullException">The context or save delegate is null.</exception>
        /// <exception cref="NestedSetException">Tracked hierarchy work requires asynchronous coordination.</exception>
        public int SaveNestedSetChanges(
            bool acceptAllChangesOnSuccess,
            [InstantHandle] Func<int> saveChanges
        )
        {
            var savedCount = NestedSetSaveChanges.ExecuteSynchronous(context, saveChanges);

            if (acceptAllChangesOnSuccess)
            {
                context.ChangeTracker.AcceptAllChanges();
            }

            return savedCount;
        }

        /// <summary>Creates a metadata-validated, composable facade for one configured hierarchy entity.</summary>
        /// <typeparam name="TEntity">
        /// The entity configured through <see cref="NestedSetEntityTypeBuilderExtensions.HasNestedSet{TEntity}" />.
        /// </typeparam>
        /// <returns>A lightweight facade over the context's normal <see cref="DbSet{TEntity}" />.</returns>
        /// <exception cref="InvalidOperationException">
        /// The entity is absent or is not configured as a nested set.
        /// </exception>
        public NestedSet<TEntity> NestedSet<TEntity>()
            where TEntity : class => new(context);

        /// <summary>Creates a facade for one uniquely named shared-type hierarchy entity.</summary>
        /// <typeparam name="TEntity">The shared CLR type used by the configured hierarchy entity.</typeparam>
        /// <param name="entityTypeName">
        /// The unique EF entity-type name supplied when the shared type was configured.
        /// </param>
        /// <returns>A lightweight facade over the named shared <see cref="DbSet{TEntity}" />.</returns>
        /// <exception cref="ArgumentException">The entity-type name is empty.</exception>
        /// <exception cref="InvalidOperationException">
        ///     The named entity is absent, uses another CLR type, or is not configured as a nested set.
        /// </exception>
        public NestedSet<TEntity> NestedSet<TEntity>(
            string entityTypeName
        )
            where TEntity : class => new(context, entityTypeName);
    }
}

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class ConvertedTextCollationTests
{
    /// <summary>Seeds the aliased tree of the custom reference converter.</summary>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    /// <returns>The seeded tree that the caller owns.</returns>
    private Task<ConvertedTextTree<ReferenceTextKey, ReferenceTextKey?>> ArrangeReferenceTreeAsync(
        CancellationToken cancellationToken
    ) => ArrangeTreeAsync<ReferenceTextCollationContext, ReferenceTextKey, ReferenceTextKey?>(
        static options => new ReferenceTextCollationContext(options),
        ReferenceKey,
        cancellationToken: cancellationToken);

    /// <summary>Seeds the aliased tree of the custom value converter.</summary>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    /// <returns>The seeded tree that the caller owns.</returns>
    private Task<ConvertedTextTree<ValueTextKey, ValueTextKey?>> ArrangeValueTreeAsync(
        CancellationToken cancellationToken
    ) => ArrangeTreeAsync<ValueTextCollationContext, ValueTextKey, ValueTextKey?>(
        static options => new ValueTextCollationContext(options),
        ValueKey,
        cancellationToken: cancellationToken);

    /// <summary>Seeds the aliased tree of the explicit built-in enum converter.</summary>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    /// <returns>The seeded tree that the caller owns.</returns>
    private Task<ConvertedTextTree<EnumTextKey, EnumTextKey?>> ArrangeExplicitEnumTreeAsync(
        CancellationToken cancellationToken
    ) => ArrangeTreeAsync<EnumTextCollationContext, EnumTextKey, EnumTextKey?>(
        static options => new EnumTextCollationContext(options),
        EnumKey,
        cancellationToken: cancellationToken);

    /// <summary>Seeds the aliased tree of the implicit enum conversion.</summary>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    /// <returns>The seeded tree that the caller owns.</returns>
    private Task<ConvertedTextTree<EnumTextKey, EnumTextKey?>> ArrangeImplicitEnumTreeAsync(
        CancellationToken cancellationToken
    ) => ArrangeTreeAsync<ImplicitEnumTextCollationContext, EnumTextKey, EnumTextKey?>(
        static options => new ImplicitEnumTextCollationContext(options),
        EnumKey,
        cancellationToken: cancellationToken);

    /// <summary>Creates the reference key of one node name.</summary>
    private static ReferenceTextKey ReferenceKey(
        string value
    ) => new(value);

    /// <summary>Creates the reference parent key of one node name.</summary>
    private static ReferenceTextKey ReferenceParent(
        string value
    ) => new(value);

    /// <summary>Creates the value key of one node name.</summary>
    private static ValueTextKey ValueKey(
        string value
    ) => new(value);

    /// <summary>Creates the nullable value parent key of one node name.</summary>
    private static ValueTextKey? ValueParent(
        string value
    ) => new ValueTextKey(value);

    /// <summary>Parses the enum key of one node name independently of its casing.</summary>
    private static EnumTextKey EnumKey(
        string value
    ) => Enum.Parse<EnumTextKey>(value, true);

    /// <summary>Parses the nullable enum parent key of one node name independently of its casing.</summary>
    private static EnumTextKey? EnumParent(
        string value
    ) => Enum.Parse<EnumTextKey>(value, true);

    /// <summary>Seeds one aliased adjacency tree whose stored parents use lowercase provider aliases.</summary>
    /// <param name="create">Creates the context of the case from its options.</param>
    /// <param name="key">Converts a node name into the key type of the case.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    /// <returns>The seeded tree that the caller owns.</returns>
    private async Task<ConvertedTextTree<TKey, TParent>> ArrangeTreeAsync<TContext, TKey, TParent>(
        Func<DbContextOptions<TContext>, TContext> create,
        Func<string, TKey> key,
        CancellationToken cancellationToken
    )
        where TContext : DbContext
        where TKey : notnull
    {
        var context = await _fixture.CreateContextAsync(Engine, create, cancellationToken: cancellationToken);

        try
        {
            await context
                .Set<ConvertedTextCollationNode<TKey, TParent>>()
                .ExecuteDeleteAsync(cancellationToken);

            var hierarchy = context.NestedSet<ConvertedTextCollationNode<TKey, TParent>>();
            var treeId = Guid.NewGuid();
            await hierarchy.InsertForestAsync(
                [
                    new NestedSetTreeImport<ConvertedTextCollationNode<TKey, TParent>, Guid>(
                        treeId,
                        new NestedSetBranch<ConvertedTextCollationNode<TKey, TParent>>(
                            new ConvertedTextCollationNode<TKey, TParent>
                            {
                                Id = key("ROOT"),
                                Name = "Root",
                            },
                            [
                                new NestedSetBranch<ConvertedTextCollationNode<TKey, TParent>>(
                                    new ConvertedTextCollationNode<TKey, TParent>
                                    {
                                        Id = key("CHILD"),
                                        Name = "A",
                                    },
                                    [
                                        new NestedSetBranch<ConvertedTextCollationNode<TKey, TParent>>(
                                            new ConvertedTextCollationNode<TKey, TParent>
                                            {
                                                Id = key("LEAF"),
                                                Name = "Leaf",
                                            }),
                                    ]),
                                new NestedSetBranch<ConvertedTextCollationNode<TKey, TParent>>(
                                    new ConvertedTextCollationNode<TKey, TParent>
                                    {
                                        Id = key("OTHER"),
                                        Name = "B",
                                    }),
                            ])),
                ],
                cancellationToken);

            await LowerParentsAsync<TKey, TParent>(context, cancellationToken: cancellationToken);
            context.ChangeTracker.Clear();

            return new ConvertedTextTree<TKey, TParent>(context, hierarchy, treeId);
        }
        catch
        {
            // WHY: A failed arrangement never transfers ownership to the caller's await-using declaration.
            await context.DisposeAsync();

            throw;
        }
    }

    /// <summary>Stores lowercase provider aliases, including values normalized on enum materialization.</summary>
    /// <param name="context">The context that runs the database work.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    private static Task<int> LowerParentsAsync<TKey, TParent>(
        DbContext context,
        CancellationToken cancellationToken
    )
    {
        var entity = context.Model.FindEntityType(typeof(ConvertedTextCollationNode<TKey, TParent>))!;
        var store = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
        var sql = context.GetService<ISqlGenerationHelper>();
        var table = sql.DelimitIdentifier(store.Name, store.Schema);
        var parent = sql.DelimitIdentifier(entity.FindProperty("ParentId")!.GetColumnName(store)!);

        // WHY: Model enum aliases materialize to the same value. Writing the provider representation directly
        // proves the SQL join uses principal equality instead of accidentally testing canonical CLR spellings.
        var command = $"UPDATE {table} SET {parent} = LOWER({parent}) WHERE {parent} IS NOT NULL";

        return context.Database.ExecuteSqlRawAsync(command, cancellationToken);
    }

    /// <summary>Creates the structural projection of the seeded tree without executing it.</summary>
    /// <param name="tree">The seeded tree.</param>
    /// <returns>The structural query of the tree's store.</returns>
    private static IQueryable<NestedSetNode<TKey>> ArrangeStructure<TKey, TParent>(
        ConvertedTextTree<TKey, TParent> tree
    )
        where TKey : notnull
    {
        var entity = tree.Context.Model.FindEntityType(typeof(ConvertedTextCollationNode<TKey, TParent>))!;

        return new NestedSetStore<ConvertedTextCollationNode<TKey, TParent>, TKey, Guid, NestedSetNoScope>(
            tree.Context,
            entity,
            default,
            tree.TreeId).Structure;
    }

    /// <summary>Tracks the whole tree and changes the child's parent through an alias and its order name.</summary>
    /// <param name="tree">The seeded tree.</param>
    /// <param name="key">Converts a node name into the key type of the case.</param>
    /// <param name="parent">Converts a node name into the parent key type of the case.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    /// <returns>Every tracked node of the tree.</returns>
    private static async Task<ConvertedTextCollationNode<TKey, TParent>[]> ArrangeTrackedReparentAsync<TKey, TParent>(
        ConvertedTextTree<TKey, TParent> tree,
        Func<string, TKey> key,
        Func<string, TParent> parent,
        CancellationToken cancellationToken
    )
        where TKey : notnull
    {
        var tracked = await tree
            .Context
            .Set<ConvertedTextCollationNode<TKey, TParent>>()
            .ToArrayAsync(cancellationToken);

        var child = tracked.Single(node => node.Id.Equals(key("CHILD")));
        child.ParentId = parent("oThEr");
        child.Name = "Z";

        return tracked;
    }

    /// <summary>Tracks only the child and changes its parent through an alias and its order name.</summary>
    /// <param name="tree">The seeded tree.</param>
    /// <param name="key">Converts a node name into the key type of the case.</param>
    /// <param name="parent">Converts a node name into the parent key type of the case.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    /// <returns>The tracked child with its pending change.</returns>
    private static async Task<ConvertedTextCollationNode<TKey, TParent>> ArrangePendingReparentAsync<TKey, TParent>(
        ConvertedTextTree<TKey, TParent> tree,
        Func<string, TKey> key,
        Func<string, TParent> parent,
        CancellationToken cancellationToken
    )
        where TKey : notnull
    {
        var child = await tree
            .Context
            .Set<ConvertedTextCollationNode<TKey, TParent>>()
            .SingleAsync(node => node.Id.Equals(key("CHILD")), cancellationToken);

        child.ParentId = parent("oThEr");
        child.Name = "Z";

        return child;
    }

    /// <summary>Renames the child in storage so that rule ordering must place it after its sibling.</summary>
    /// <param name="tree">The seeded tree.</param>
    /// <param name="key">Converts a node name into the key type of the case.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    private static Task<int> ArrangeRenamedChildAsync<TKey, TParent>(
        ConvertedTextTree<TKey, TParent> tree,
        Func<string, TKey> key,
        CancellationToken cancellationToken
    )
        where TKey : notnull => tree
        .Context
        .Set<ConvertedTextCollationNode<TKey, TParent>>()
        .Where(node => node.Id.Equals(key("CHILD")))
        .ExecuteUpdateAsync(setters => setters.SetProperty(node => node.Name, "Z"), cancellationToken);

    /// <summary>Owns the context of one seeded aliased tree and its facade.</summary>
    /// <typeparam name="TKey">The model key type of the converter shape.</typeparam>
    /// <typeparam name="TParent">The model parent key type of the converter shape.</typeparam>
    private sealed class ConvertedTextTree<TKey, TParent> : IAsyncDisposable
    {
        /// <summary>Retains the seeded context, its facade and the identity of the seeded tree.</summary>
        /// <param name="context">The context of the converter shape.</param>
        /// <param name="hierarchy">The facade of the converter shape.</param>
        /// <param name="treeId">The identity of the seeded tree.</param>
        internal ConvertedTextTree(
            DbContext context,
            NestedSet<ConvertedTextCollationNode<TKey, TParent>> hierarchy,
            Guid treeId
        )
        {
            Context = context;
            Hierarchy = hierarchy;
            TreeId = treeId;
        }

        /// <summary>Gets the context of the converter shape.</summary>
        internal DbContext Context { get; }

        /// <summary>Gets the facade of the converter shape.</summary>
        internal NestedSet<ConvertedTextCollationNode<TKey, TParent>> Hierarchy { get; }

        /// <summary>Gets the identity of the seeded tree.</summary>
        internal Guid TreeId { get; }

        /// <inheritdoc />
        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }
}

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class ConvertedTextCollationTests
{
    /// <summary>Asserts aliased parent and child navigation and the collation in its generated SQL.</summary>
    /// <param name="tree">The seeded tree.</param>
    /// <param name="key">Converts a node name into the key type of the case.</param>
    /// <param name="navigation">The navigation queries and their rows.</param>
    /// <param name="cancellationToken">The caller's token for the read-only validation.</param>
    private static async Task AssertAliasedNavigationAsync<TKey, TParent>(
        ConvertedTextTree<TKey, TParent> tree,
        Func<string, TKey> key,
        AliasedNavigation<TKey, TParent> navigation,
        CancellationToken cancellationToken
    )
        where TKey : notnull
    {
        var entity = tree.Context.Model.FindEntityType(typeof(ConvertedTextCollationNode<TKey, TParent>))!;
        var property = entity.FindProperty("Id")!;
        var collation = NestedSetCollations.Resolve(tree.Context, property, entity);
        Assert.Equal(
            key("ROOT"),
            Assert.Single(navigation.ParentRows)
                .Id);

        Assert.Equal(new[] { key("CHILD"), key("OTHER") }, navigation.ChildRows.Select(node => node.Id));
        Assert.Equal(
            key("CHILD"),
            Assert.Single(navigation.LeafParents)
                .Id);

        if (property.GetTypeMapping()
                .Converter!.ProviderClrType
            == typeof(string))
        {
            Assert.NotNull(collation);
            Assert.Contains(collation, navigation.Parents.ToQueryString(), StringComparison.Ordinal);
            Assert.Contains(collation, navigation.Children.ToQueryString(), StringComparison.Ordinal);
        }
        else
        {
            // WHY: SQLite and Doka select an integral enum converter even for a declared text column. Collation must
            // follow the effective conversion rather than inferring text identity from the column type name.
            Assert.Equal(
                typeof(int),
                property.GetTypeMapping()
                    .Converter!.ProviderClrType);

            Assert.True(
                tree.Context.Database.IsSqlite()
                || tree.Context.GetService<IDatabaseProvider>()
                    .Name
                == DatabaseTestTargets.MySqlProviderName);

            Assert.Null(collation);
            Assert.DoesNotContain(" COLLATE ", navigation.Parents.ToQueryString(), StringComparison.OrdinalIgnoreCase);
        }

        await AssertValidAsync(tree.Hierarchy, tree.TreeId, cancellationToken: cancellationToken);
    }

    /// <summary>Asserts nullable parents of the structural rows and SQL without CASE or payload columns.</summary>
    /// <param name="stored">The materialized structural rows.</param>
    /// <param name="key">Converts a node name into the key type of the case.</param>
    /// <param name="sql">The generated structural SQL.</param>
    private static void AssertStructure<TKey>(
        NestedSetNode<TKey>[] stored,
        Func<string, TKey> key,
        string sql
    )
        where TKey : notnull
    {
        Assert.Equal(4, stored.Length);
        Assert.False(
            Assert.Single(stored, node => node.Key.Equals(key("ROOT")))
                .Parent.HasValue);

        Assert.True(
            Assert.Single(stored, node => node.Key.Equals(key("LEAF")))
                .Parent.HasValue);

        Assert.DoesNotContain("CASE", sql, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Name", sql, StringComparison.Ordinal);
        Assert.Contains("ParentId", sql, StringComparison.Ordinal);
    }

    /// <summary>Asserts that the deleted child's leaf moved up and the root's children stayed dense.</summary>
    /// <param name="tree">The tree that performed the deletion.</param>
    /// <param name="key">Converts a node name into the key type of the case.</param>
    /// <param name="cancellationToken">The caller's token for the read-only verification queries.</param>
    private static async Task AssertChildDeletedAsync<TKey, TParent>(
        ConvertedTextTree<TKey, TParent> tree,
        Func<string, TKey> key,
        CancellationToken cancellationToken
    )
        where TKey : notnull
    {
        var children = await tree
            .Hierarchy
            .ChildrenOf(key("rOoT"))
            .ToArrayAsync(cancellationToken);

        Assert.Equal(new[] { key("OTHER"), key("LEAF") }, children.Select(node => node.Id));
        Assert.Equal(new long[] { 0, 1 }, children.Select(node => node.Position));
        Assert.Equal(
            key("ROOT"),
            (await tree
                .Hierarchy
                .ParentOf(key("lEaF"))
                .SingleAsync(cancellationToken)).Id);

        await AssertValidAsync(tree.Hierarchy, tree.TreeId, cancellationToken: cancellationToken);
    }

    /// <summary>Asserts that the leaf left the child's group and joined the other node's group.</summary>
    /// <param name="tree">The tree that performed the move.</param>
    /// <param name="key">Converts a node name into the key type of the case.</param>
    /// <param name="cancellationToken">The caller's token for the read-only verification queries.</param>
    private static async Task AssertLeafMovedAsync<TKey, TParent>(
        ConvertedTextTree<TKey, TParent> tree,
        Func<string, TKey> key,
        CancellationToken cancellationToken
    )
        where TKey : notnull
    {
        Assert.Empty(
            await tree
                .Hierarchy
                .ChildrenOf(key("cHiLd"))
                .ToArrayAsync(cancellationToken));

        Assert.Equal(
            key("LEAF"),
            (await tree
                .Hierarchy
                .ChildrenOf(key("oThEr"))
                .SingleAsync(cancellationToken)).Id);

        Assert.Equal(
            key("OTHER"),
            (await tree
                .Hierarchy
                .ParentOf(key("lEaF"))
                .SingleAsync(cancellationToken)).Id);

        await AssertValidAsync(tree.Hierarchy, tree.TreeId, cancellationToken: cancellationToken);
    }

    /// <summary>Asserts the managed reparent kept descendants and refreshed every tracked row unchanged.</summary>
    /// <param name="tree">The tree that saved the change.</param>
    /// <param name="key">Converts a node name into the key type of the case.</param>
    /// <param name="tracked">Every tracked node of the tree.</param>
    /// <param name="cancellationToken">The caller's token for the read-only verification queries.</param>
    private static async Task AssertManagedReparentAsync<TKey, TParent>(
        ConvertedTextTree<TKey, TParent> tree,
        Func<string, TKey> key,
        ConvertedTextCollationNode<TKey, TParent>[] tracked,
        CancellationToken cancellationToken
    )
        where TKey : notnull
    {
        Assert.Equal(
            key("OTHER"),
            (await tree
                .Hierarchy
                .ParentOf(key("cHiLd"))
                .SingleAsync(cancellationToken)).Id);

        Assert.Equal(
            key("CHILD"),
            (await tree
                .Hierarchy
                .ParentOf(key("lEaF"))
                .SingleAsync(cancellationToken)).Id);

        var stored = await tree
            .Hierarchy
            .InTree(tree.TreeId)
            .Nodes
            .ToArrayAsync(cancellationToken);

        Assert.All(
            tracked,
            node =>
            {
                var row = Assert.Single(stored, candidate => candidate.Id.Equals(node.Id));
                Assert.Equal(
                    (row.Left, row.Right, row.Depth, row.Position),
                    (node.Left, node.Right, node.Depth, node.Position));

                Assert.Equal(
                    EntityState.Unchanged,
                    tree.Context.Entry(node)
                        .State);
            });

        await AssertValidAsync(tree.Hierarchy, tree.TreeId, cancellationToken: cancellationToken);
    }

    /// <summary>Asserts that rebuilding ordered the renamed child last and kept the leaf below it.</summary>
    /// <param name="tree">The tree that was rebuilt.</param>
    /// <param name="key">Converts a node name into the key type of the case.</param>
    /// <param name="cancellationToken">The caller's token for the read-only verification queries.</param>
    private static async Task AssertRebuiltOrderAsync<TKey, TParent>(
        ConvertedTextTree<TKey, TParent> tree,
        Func<string, TKey> key,
        CancellationToken cancellationToken
    )
        where TKey : notnull
    {
        var children = await tree
            .Hierarchy
            .ChildrenOf(key("rOoT"))
            .ToArrayAsync(cancellationToken);

        Assert.Equal(new[] { key("OTHER"), key("CHILD") }, children.Select(node => node.Id));
        Assert.Equal(
            key("CHILD"),
            (await tree
                .Hierarchy
                .ParentOf(key("lEaF"))
                .SingleAsync(cancellationToken)).Id);

        await AssertValidAsync(tree.Hierarchy, tree.TreeId, cancellationToken: cancellationToken);
    }

    /// <summary>Asserts the expected rejection code and an unchanged, valid persisted tree.</summary>
    /// <param name="tree">The tree that rejected the request.</param>
    /// <param name="failure">The rejection of the request.</param>
    /// <param name="code">The expected error code.</param>
    /// <param name="before">The persisted rows captured before the request.</param>
    /// <param name="cancellationToken">The caller's token for the read-only verification queries.</param>
    private static async Task AssertRejectedWithoutChangeAsync<TKey, TParent>(
        ConvertedTextTree<TKey, TParent> tree,

        // WHY: This Assert helper reads the parameter only inside assertions, which is its whole purpose.
        // ReSharper disable once ParameterOnlyUsedForPreconditionCheck.Local
        NestedSetException failure,

        // WHY: This Assert helper reads the parameter only inside assertions, which is its whole purpose.
        // ReSharper disable once ParameterOnlyUsedForPreconditionCheck.Local
        NestedSetErrorCode code,
        (TKey, TParent, Guid, long, long, int, long, string)[] before,
        CancellationToken cancellationToken
    )
        where TKey : notnull
    {
        Assert.Equal(code, failure.Code);
        Assert.Equal(before, await SnapshotAsync<TKey, TParent>(tree.Context, cancellationToken: cancellationToken));
        await AssertValidAsync(tree.Hierarchy, tree.TreeId, cancellationToken: cancellationToken);
    }

    /// <summary>Asserts restored rows and the caller's retained pending change after a late callback failure.</summary>
    /// <param name="tree">The tree whose save failed.</param>
    /// <param name="rollback">The failure, the rows before the save and the pending change.</param>
    /// <param name="cancellationToken">The caller's token for the read-only verification queries.</param>
    private static async Task AssertRolledBackAsync<TKey, TParent>(
        ConvertedTextTree<TKey, TParent> tree,
        PendingRollback<TKey, TParent> rollback,
        CancellationToken cancellationToken
    )
        where TKey : notnull
    {
        Assert.Equal("Converted collation rollback probe.", rollback.Failure.Message);
        Assert.Equal(
            rollback.Before,
            await SnapshotAsync<TKey, TParent>(tree.Context, cancellationToken: cancellationToken));

        Assert.Equal(rollback.PendingParent, rollback.Child.ParentId);
        Assert.Equal("Z", rollback.Child.Name);
        Assert.Equal(
            EntityState.Modified,
            tree.Context.Entry(rollback.Child)
                .State);

        await AssertValidAsync(tree.Hierarchy, tree.TreeId, cancellationToken: cancellationToken);
    }

    /// <summary>Holds the aliased navigation queries of one case and their materialized rows.</summary>
    /// <param name="Parents">The parent query of the child alias.</param>
    /// <param name="Children">The children query of the root alias.</param>
    /// <param name="ParentRows">The rows of the parent query.</param>
    /// <param name="ChildRows">The rows of the children query.</param>
    /// <param name="LeafParents">The parent rows of the leaf alias.</param>
    private sealed record AliasedNavigation<TKey, TParent>(
        IQueryable<ConvertedTextCollationNode<TKey, TParent>> Parents,
        IQueryable<ConvertedTextCollationNode<TKey, TParent>> Children,
        ConvertedTextCollationNode<TKey, TParent>[] ParentRows,
        ConvertedTextCollationNode<TKey, TParent>[] ChildRows,
        ConvertedTextCollationNode<TKey, TParent>[] LeafParents
    );

    /// <summary>Holds the outcome of a failed save and the caller's pending change.</summary>
    /// <param name="Failure">The callback failure surfaced by the save.</param>
    /// <param name="Before">The persisted rows captured before the save.</param>
    /// <param name="Child">The tracked child with the pending change.</param>
    /// <param name="PendingParent">The parent the pending change assigned.</param>
    private sealed record PendingRollback<TKey, TParent>(
        InvalidOperationException Failure,
        (TKey, TParent, Guid, long, long, int, long, string)[] Before,
        ConvertedTextCollationNode<TKey, TParent> Child,
        TParent PendingParent
    );
}

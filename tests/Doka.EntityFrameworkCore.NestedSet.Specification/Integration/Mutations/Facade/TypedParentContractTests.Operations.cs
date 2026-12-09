namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class TypedParentContractTests
{
    /// <summary>Creates the scoped facade of one reset model and inserts its default-key root.</summary>
    /// <param name="context">The context of the reset model.</param>
    /// <param name="create">Creates a node with the given key.</param>
    /// <param name="treeId">The tree that receives the default-key root.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    /// <returns>The scoped facade that contains the default-key root.</returns>
    private static async Task<ScopedNestedSet<TEntity, int>> ArrangeDefaultKeyRootAsync<TEntity, TKey>(
        DbContext context,
        Func<TKey, TEntity> create,
        Guid treeId,
        CancellationToken cancellationToken
    )
        where TEntity : class, IScopedNestedSetNode<TKey, Guid, int>
        where TKey : struct
    {
        var hierarchy = context
            .NestedSet<TEntity>()
            .ForScope(7);

        await hierarchy.InsertRootAsync(create(default), treeId, cancellationToken);

        return hierarchy;
    }

    /// <summary>Asserts that a child inserted below the default-key root keeps a present default parent.</summary>
    /// <param name="hierarchy">The scoped facade that received the insertion.</param>
    /// <param name="child">The inserted child instance.</param>
    /// <param name="childKey">The key of the inserted child.</param>
    /// <param name="parent">Reads the parent key of a node.</param>
    /// <param name="cancellationToken">The caller's token for the read-only verification queries.</param>
    private static async Task AssertInsertedBelowDefaultKeyAsync<TEntity, TKey>(
        ScopedNestedSet<TEntity, int> hierarchy,
        TEntity child,
        TKey childKey,
        Func<TEntity, TKey?> parent,
        CancellationToken cancellationToken
    )
        where TEntity : class, IScopedNestedSetNode<TKey, Guid, int>
        where TKey : struct
    {
        Assert.True(
            parent(child)
                .HasValue);

        Assert.Equal(
            default,
            parent(child)
                .GetValueOrDefault());

        Assert.Equal(
            default,
            (await hierarchy
                .ParentOf(childKey)
                .SingleAsync(cancellationToken)).Id);

        var stored = await hierarchy
            .InTree(s_source)
            .Nodes
            .ToArrayAsync(cancellationToken);

        var root = Assert.Single(stored, node => EqualityComparer<TKey>.Default.Equals(node.Id, default));
        Assert.False(
            parent(root)
                .HasValue);

        Assert.Equal(
            childKey,
            (await hierarchy
                .ChildrenOf(default(TKey))
                .SingleAsync(cancellationToken)).Id);

        Assert.Equal((1L, 4L, 0), (root.Left, root.Right, root.Depth));
        Assert.True(
            (await hierarchy
                .InTree(s_source)
                .ValidateAsync(NestedSetValidationLevel.Full, cancellationToken)).IsValid);
    }

    /// <summary>Asserts that a child moved below the default-key root keeps a present default parent.</summary>
    /// <param name="hierarchy">The scoped facade that performed the move.</param>
    /// <param name="childKey">The key of the moved child.</param>
    /// <param name="otherRootKey">The key of the child's original root.</param>
    /// <param name="parent">Reads the parent key of a node.</param>
    /// <param name="cancellationToken">The caller's token for the read-only verification queries.</param>
    private static async Task AssertReparentedToDefaultKeyAsync<TEntity, TKey>(
        ScopedNestedSet<TEntity, int> hierarchy,
        TKey childKey,
        TKey otherRootKey,
        Func<TEntity, TKey?> parent,
        CancellationToken cancellationToken
    )
        where TEntity : class, IScopedNestedSetNode<TKey, Guid, int>
        where TKey : struct
    {
        var child = await hierarchy
            .ChildrenOf(default(TKey))
            .SingleAsync(cancellationToken);

        Assert.Equal(childKey, child.Id);
        Assert.True(
            parent(child)
                .HasValue);

        Assert.Equal(
            default,
            parent(child)
                .GetValueOrDefault());

        Assert.Equal((s_target, 2L, 3L, 1), (child.TreeId, child.Left, child.Right, child.Depth));
        Assert.Equal(
            default,
            (await hierarchy
                .ParentOf(childKey)
                .SingleAsync(cancellationToken)).Id);

        Assert.Empty(
            await hierarchy
                .ChildrenOf(otherRootKey)
                .ToArrayAsync(cancellationToken));

        Assert.True(
            (await hierarchy
                .InTree(s_source)
                .ValidateAsync(NestedSetValidationLevel.Full, cancellationToken)).IsValid);

        Assert.True(
            (await hierarchy
                .InTree(s_target)
                .ValidateAsync(NestedSetValidationLevel.Full, cancellationToken)).IsValid);
    }

    /// <summary>Asserts that the detached subtree and the default-key root both have an absent parent.</summary>
    /// <param name="hierarchy">The scoped facade that performed the detachment.</param>
    /// <param name="childKey">The key of the detached child.</param>
    /// <param name="parent">Reads the parent key of a node.</param>
    /// <param name="cancellationToken">The caller's token for the read-only verification queries.</param>
    private static async Task AssertDetachedFromDefaultKeyAsync<TEntity, TKey>(
        ScopedNestedSet<TEntity, int> hierarchy,
        TKey childKey,
        Func<TEntity, TKey?> parent,
        CancellationToken cancellationToken
    )
        where TEntity : class, IScopedNestedSetNode<TKey, Guid, int>
        where TKey : struct
    {
        var source = await hierarchy
            .InTree(s_source)
            .Nodes
            .SingleAsync(cancellationToken);

        Assert.Equal(default, source.Id);
        Assert.False(
            parent(source)
                .HasValue);

        Assert.Equal((1L, 2L, 0), (source.Left, source.Right, source.Depth));
        var detached = await hierarchy
            .InTree(s_target)
            .Nodes
            .ToArrayAsync(cancellationToken);

        Assert.Equal(2, detached.Length);
        Assert.False(
            parent(detached[0])
                .HasValue);

        Assert.True(
            parent(detached[1])
                .HasValue);

        Assert.Equal(
            childKey,
            parent(detached[1])
                .GetValueOrDefault());

        Assert.Empty(
            await hierarchy
                .ParentOf(childKey)
                .ToArrayAsync(cancellationToken));

        Assert.Empty(
            await hierarchy
                .ChildrenOf(default(TKey))
                .ToArrayAsync(cancellationToken));

        Assert.True(
            (await hierarchy
                .InTree(s_target)
                .ValidateAsync(NestedSetValidationLevel.Full, cancellationToken)).IsValid);
    }
}

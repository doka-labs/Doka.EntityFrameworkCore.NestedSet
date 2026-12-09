namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class ConvertedTextCollationTests
{
    /// <summary>
    /// Rebuilding a tree keyed by a custom reference converter resolves canonical parents and rule order.
    /// </summary>
    [Fact]
    public async Task RebuildAsync_ReferenceTextAliases_ResolveCanonicalParents()
    {
        // Arrange
        await using var tree = await ArrangeReferenceTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        await ArrangeRenamedChildAsync(tree, ReferenceKey, cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await tree
            .Hierarchy
            .InTree(tree.TreeId)
            .RebuildAsync(TestContext.Current.CancellationToken);

        // Assert
        await AssertRebuiltOrderAsync(tree, ReferenceKey, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Rebuilding a tree keyed by a custom value converter resolves canonical parents and rule order.
    /// </summary>
    [Fact]
    public async Task RebuildAsync_ValueTextAliases_ResolveCanonicalParents()
    {
        // Arrange
        await using var tree = await ArrangeValueTreeAsync(cancellationToken: TestContext.Current.CancellationToken);

        await ArrangeRenamedChildAsync(tree, ValueKey, cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await tree
            .Hierarchy
            .InTree(tree.TreeId)
            .RebuildAsync(TestContext.Current.CancellationToken);

        // Assert
        await AssertRebuiltOrderAsync(tree, ValueKey, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Rebuilding a tree keyed by an explicit built-in enum converter resolves canonical parents and rule order.
    /// </summary>
    [Fact]
    public async Task RebuildAsync_ExplicitEnumTextAliases_ResolveCanonicalParents()
    {
        // Arrange
        await using var tree = await ArrangeExplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        await ArrangeRenamedChildAsync(tree, EnumKey, cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await tree
            .Hierarchy
            .InTree(tree.TreeId)
            .RebuildAsync(TestContext.Current.CancellationToken);

        // Assert
        await AssertRebuiltOrderAsync(tree, EnumKey, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Rebuilding a tree keyed by an implicit enum conversion resolves canonical parents and rule order.
    /// </summary>
    [Fact]
    public async Task RebuildAsync_ImplicitEnumTextAliases_ResolveCanonicalParents()
    {
        // Arrange
        await using var tree = await ArrangeImplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        await ArrangeRenamedChildAsync(tree, EnumKey, cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await tree
            .Hierarchy
            .InTree(tree.TreeId)
            .RebuildAsync(TestContext.Current.CancellationToken);

        // Assert
        await AssertRebuiltOrderAsync(tree, EnumKey, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// An insertion below a missing alias of a custom reference converter preserves the entire persisted tree.
    /// </summary>
    [Fact]
    public async Task InsertChildAsync_ReferenceTextMissingParentAlias_PreservesTree()
    {
        // Arrange
        await using var tree = await ArrangeReferenceTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var before = await SnapshotAsync<ReferenceTextKey, ReferenceTextKey?>(
            tree.Context,
            cancellationToken: TestContext.Current.CancellationToken);

        var node = new ConvertedTextCollationNode<ReferenceTextKey, ReferenceTextKey?>
        {
            Id = ReferenceKey("MISSING"),
            Name = "Missing",
        };

        // Act
        var failure = await Assert.ThrowsAsync<NestedSetException>(() => tree.Hierarchy.InsertChildAsync(
            node,
            ReferenceKey("mIsSiNg"),
            TestContext.Current.CancellationToken));

        // Assert
        await AssertRejectedWithoutChangeAsync(
            tree,
            failure,
            NestedSetErrorCode.NodeNotFound,
            before,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// An insertion below a missing alias of a custom value converter preserves the entire persisted tree.
    /// </summary>
    [Fact]
    public async Task InsertChildAsync_ValueTextMissingParentAlias_PreservesTree()
    {
        // Arrange
        await using var tree = await ArrangeValueTreeAsync(cancellationToken: TestContext.Current.CancellationToken);

        var before = await SnapshotAsync<ValueTextKey, ValueTextKey?>(
            tree.Context,
            cancellationToken: TestContext.Current.CancellationToken);

        var node = new ConvertedTextCollationNode<ValueTextKey, ValueTextKey?>
        {
            Id = ValueKey("MISSING"),
            Name = "Missing",
        };

        // Act
        var failure = await Assert.ThrowsAsync<NestedSetException>(() => tree.Hierarchy.InsertChildAsync(
            node,
            ValueKey("mIsSiNg"),
            TestContext.Current.CancellationToken));

        // Assert
        await AssertRejectedWithoutChangeAsync(
            tree,
            failure,
            NestedSetErrorCode.NodeNotFound,
            before,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// An insertion below a missing alias of an explicit built-in enum converter preserves the entire persisted tree.
    /// </summary>
    [Fact]
    public async Task InsertChildAsync_ExplicitEnumTextMissingParentAlias_PreservesTree()
    {
        // Arrange
        await using var tree = await ArrangeExplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var before = await SnapshotAsync<EnumTextKey, EnumTextKey?>(
            tree.Context,
            cancellationToken: TestContext.Current.CancellationToken);

        var node = new ConvertedTextCollationNode<EnumTextKey, EnumTextKey?>
        {
            Id = EnumKey("MISSING"),
            Name = "Missing",
        };

        // Act
        var failure = await Assert.ThrowsAsync<NestedSetException>(() => tree.Hierarchy.InsertChildAsync(
            node,
            EnumKey("mIsSiNg"),
            TestContext.Current.CancellationToken));

        // Assert
        await AssertRejectedWithoutChangeAsync(
            tree,
            failure,
            NestedSetErrorCode.NodeNotFound,
            before,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// An insertion below a missing alias of an implicit enum conversion preserves the entire persisted tree.
    /// </summary>
    [Fact]
    public async Task InsertChildAsync_ImplicitEnumTextMissingParentAlias_PreservesTree()
    {
        // Arrange
        await using var tree = await ArrangeImplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var before = await SnapshotAsync<EnumTextKey, EnumTextKey?>(
            tree.Context,
            cancellationToken: TestContext.Current.CancellationToken);

        var node = new ConvertedTextCollationNode<EnumTextKey, EnumTextKey?>
        {
            Id = EnumKey("MISSING"),
            Name = "Missing",
        };

        // Act
        var failure = await Assert.ThrowsAsync<NestedSetException>(() => tree.Hierarchy.InsertChildAsync(
            node,
            EnumKey("mIsSiNg"),
            TestContext.Current.CancellationToken));

        // Assert
        await AssertRejectedWithoutChangeAsync(
            tree,
            failure,
            NestedSetErrorCode.NodeNotFound,
            before,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Moving a root below its own leaf through aliases of a custom reference converter preserves the tree.
    /// </summary>
    [Fact]
    public async Task MoveToAsync_ReferenceTextCyclicAlias_PreservesTree()
    {
        // Arrange
        await using var tree = await ArrangeReferenceTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var before = await SnapshotAsync<ReferenceTextKey, ReferenceTextKey?>(
            tree.Context,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var failure = await Assert.ThrowsAsync<NestedSetException>(() => tree.Hierarchy.MoveToAsync(
            ReferenceKey("rOoT"),
            ReferenceKey("lEaF"),
            TestContext.Current.CancellationToken));

        // Assert
        await AssertRejectedWithoutChangeAsync(
            tree,
            failure,
            NestedSetErrorCode.CycleDetected,
            before,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Moving a root below its own leaf through aliases of a custom value converter preserves the tree.
    /// </summary>
    [Fact]
    public async Task MoveToAsync_ValueTextCyclicAlias_PreservesTree()
    {
        // Arrange
        await using var tree = await ArrangeValueTreeAsync(cancellationToken: TestContext.Current.CancellationToken);

        var before = await SnapshotAsync<ValueTextKey, ValueTextKey?>(
            tree.Context,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var failure = await Assert.ThrowsAsync<NestedSetException>(() => tree.Hierarchy.MoveToAsync(
            ValueKey("rOoT"),
            ValueKey("lEaF"),
            TestContext.Current.CancellationToken));

        // Assert
        await AssertRejectedWithoutChangeAsync(
            tree,
            failure,
            NestedSetErrorCode.CycleDetected,
            before,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Moving a root below its own leaf through aliases of an explicit built-in enum converter preserves the tree.
    /// </summary>
    [Fact]
    public async Task MoveToAsync_ExplicitEnumTextCyclicAlias_PreservesTree()
    {
        // Arrange
        await using var tree = await ArrangeExplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var before = await SnapshotAsync<EnumTextKey, EnumTextKey?>(
            tree.Context,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var failure = await Assert.ThrowsAsync<NestedSetException>(() => tree.Hierarchy.MoveToAsync(
            EnumKey("rOoT"),
            EnumKey("lEaF"),
            TestContext.Current.CancellationToken));

        // Assert
        await AssertRejectedWithoutChangeAsync(
            tree,
            failure,
            NestedSetErrorCode.CycleDetected,
            before,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Moving a root below its own leaf through aliases of an implicit enum conversion preserves the tree.
    /// </summary>
    [Fact]
    public async Task MoveToAsync_ImplicitEnumTextCyclicAlias_PreservesTree()
    {
        // Arrange
        await using var tree = await ArrangeImplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var before = await SnapshotAsync<EnumTextKey, EnumTextKey?>(
            tree.Context,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var failure = await Assert.ThrowsAsync<NestedSetException>(() => tree.Hierarchy.MoveToAsync(
            EnumKey("rOoT"),
            EnumKey("lEaF"),
            TestContext.Current.CancellationToken));

        // Assert
        await AssertRejectedWithoutChangeAsync(
            tree,
            failure,
            NestedSetErrorCode.CycleDetected,
            before,
            cancellationToken: TestContext.Current.CancellationToken);
    }
}

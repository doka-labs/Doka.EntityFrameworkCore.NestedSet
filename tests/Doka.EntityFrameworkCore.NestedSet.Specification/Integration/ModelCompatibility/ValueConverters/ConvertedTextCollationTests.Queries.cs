namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class ConvertedTextCollationTests
{
    /// <summary>
    /// Case aliases of a custom reference converter use the principal's collation for parent navigation.
    /// </summary>
    [Fact]
    public async Task ParentOf_ReferenceTextAliases_UsePrincipalCollation()
    {
        // Arrange
        await using var tree = await ArrangeReferenceTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var parents = tree.Hierarchy.ParentOf(ReferenceKey("cHiLd"));
        var children = tree.Hierarchy.ChildrenOf(ReferenceKey("rOoT"));

        // Act
        var parentRows = await parents.ToArrayAsync(TestContext.Current.CancellationToken);
        var childRows = await children.ToArrayAsync(TestContext.Current.CancellationToken);
        var leafParents = await tree
            .Hierarchy
            .ParentOf(ReferenceKey("lEaF"))
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        await AssertAliasedNavigationAsync(
            tree,
            ReferenceKey,
            new AliasedNavigation<ReferenceTextKey, ReferenceTextKey?>(
                parents,
                children,
                parentRows,
                childRows,
                leafParents),
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Case aliases of a custom value converter use the principal's collation for parent navigation.</summary>
    [Fact]
    public async Task ParentOf_ValueTextAliases_UsePrincipalCollation()
    {
        // Arrange
        await using var tree = await ArrangeValueTreeAsync(cancellationToken: TestContext.Current.CancellationToken);

        var parents = tree.Hierarchy.ParentOf(ValueKey("cHiLd"));
        var children = tree.Hierarchy.ChildrenOf(ValueKey("rOoT"));

        // Act
        var parentRows = await parents.ToArrayAsync(TestContext.Current.CancellationToken);
        var childRows = await children.ToArrayAsync(TestContext.Current.CancellationToken);
        var leafParents = await tree
            .Hierarchy
            .ParentOf(ValueKey("lEaF"))
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        await AssertAliasedNavigationAsync(
            tree,
            ValueKey,
            new AliasedNavigation<ValueTextKey, ValueTextKey?>(parents, children, parentRows, childRows, leafParents),
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Case aliases of an explicit built-in enum converter use the principal's collation for parent navigation.
    /// </summary>
    [Fact]
    public async Task ParentOf_ExplicitEnumTextAliases_UsePrincipalCollation()
    {
        // Arrange
        await using var tree = await ArrangeExplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var parents = tree.Hierarchy.ParentOf(EnumKey("cHiLd"));
        var children = tree.Hierarchy.ChildrenOf(EnumKey("rOoT"));

        // Act
        var parentRows = await parents.ToArrayAsync(TestContext.Current.CancellationToken);
        var childRows = await children.ToArrayAsync(TestContext.Current.CancellationToken);
        var leafParents = await tree
            .Hierarchy
            .ParentOf(EnumKey("lEaF"))
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        await AssertAliasedNavigationAsync(
            tree,
            EnumKey,
            new AliasedNavigation<EnumTextKey, EnumTextKey?>(parents, children, parentRows, childRows, leafParents),
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Case aliases of an implicit enum conversion use the principal's collation for parent navigation.
    /// </summary>
    [Fact]
    public async Task ParentOf_ImplicitEnumTextAliases_UsePrincipalCollation()
    {
        // Arrange
        await using var tree = await ArrangeImplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var parents = tree.Hierarchy.ParentOf(EnumKey("cHiLd"));
        var children = tree.Hierarchy.ChildrenOf(EnumKey("rOoT"));

        // Act
        var parentRows = await parents.ToArrayAsync(TestContext.Current.CancellationToken);
        var childRows = await children.ToArrayAsync(TestContext.Current.CancellationToken);
        var leafParents = await tree
            .Hierarchy
            .ParentOf(EnumKey("lEaF"))
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        await AssertAliasedNavigationAsync(
            tree,
            EnumKey,
            new AliasedNavigation<EnumTextKey, EnumTextKey?>(parents, children, parentRows, childRows, leafParents),
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Structural reads of a custom reference converter materialize nullable storage once without application payload.
    /// </summary>
    [Fact]
    public async Task Structure_ReferenceTextKeys_ReadParentsWithoutPayload()
    {
        // Arrange
        await using var tree = await ArrangeReferenceTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var structure = ArrangeStructure(tree);
        var sql = structure.ToQueryString();

        // Act
        var stored = await structure.ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        AssertStructure(stored, ReferenceKey, sql);
    }

    /// <summary>
    /// Structural reads of a custom value converter materialize nullable storage once without application payload.
    /// </summary>
    [Fact]
    public async Task Structure_ValueTextKeys_ReadParentsWithoutPayload()
    {
        // Arrange
        await using var tree = await ArrangeValueTreeAsync(cancellationToken: TestContext.Current.CancellationToken);

        var structure = ArrangeStructure(tree);
        var sql = structure.ToQueryString();

        // Act
        var stored = await structure.ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        AssertStructure(stored, ValueKey, sql);
    }

    /// <summary>
    /// Structural reads of an explicit built-in enum converter materialize nullable storage once without application
    /// payload.
    /// </summary>
    [Fact]
    public async Task Structure_ExplicitEnumTextKeys_ReadParentsWithoutPayload()
    {
        // Arrange
        await using var tree = await ArrangeExplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var structure = ArrangeStructure(tree);
        var sql = structure.ToQueryString();

        // Act
        var stored = await structure.ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        AssertStructure(stored, EnumKey, sql);
    }

    /// <summary>
    /// Structural reads of an implicit enum conversion materialize nullable storage once without application payload.
    /// </summary>
    [Fact]
    public async Task Structure_ImplicitEnumTextKeys_ReadParentsWithoutPayload()
    {
        // Arrange
        await using var tree = await ArrangeImplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var structure = ArrangeStructure(tree);
        var sql = structure.ToQueryString();

        // Act
        var stored = await structure.ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        AssertStructure(stored, EnumKey, sql);
    }
}

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class ConvertedTextCollationTests
{
    /// <summary>
    /// Deleting through an alias of a custom reference converter promotes children and keeps siblings dense.
    /// </summary>
    [Fact]
    public async Task DeleteAsync_ReferenceTextAlias_PromotesChildrenDensely()
    {
        // Arrange
        await using var tree = await ArrangeReferenceTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var source = ReferenceKey("cHiLd");

        // Act
        await tree.Hierarchy.DeleteAsync(source, TestContext.Current.CancellationToken);

        // Assert
        await AssertChildDeletedAsync(tree, ReferenceKey, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Deleting through an alias of a custom value converter promotes children and keeps siblings dense.
    /// </summary>
    [Fact]
    public async Task DeleteAsync_ValueTextAlias_PromotesChildrenDensely()
    {
        // Arrange
        await using var tree = await ArrangeValueTreeAsync(cancellationToken: TestContext.Current.CancellationToken);

        var source = ValueKey("cHiLd");

        // Act
        await tree.Hierarchy.DeleteAsync(source, TestContext.Current.CancellationToken);

        // Assert
        await AssertChildDeletedAsync(tree, ValueKey, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Deleting through an alias of an explicit built-in enum converter promotes children and keeps siblings dense.
    /// </summary>
    [Fact]
    public async Task DeleteAsync_ExplicitEnumTextAlias_PromotesChildrenDensely()
    {
        // Arrange
        await using var tree = await ArrangeExplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var source = EnumKey("cHiLd");

        // Act
        await tree.Hierarchy.DeleteAsync(source, TestContext.Current.CancellationToken);

        // Assert
        await AssertChildDeletedAsync(tree, EnumKey, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Deleting through an alias of an implicit enum conversion promotes children and keeps siblings dense.
    /// </summary>
    [Fact]
    public async Task DeleteAsync_ImplicitEnumTextAlias_PromotesChildrenDensely()
    {
        // Arrange
        await using var tree = await ArrangeImplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var source = EnumKey("cHiLd");

        // Act
        await tree.Hierarchy.DeleteAsync(source, TestContext.Current.CancellationToken);

        // Assert
        await AssertChildDeletedAsync(tree, EnumKey, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Movement through aliases of a custom reference converter resolves source and target groups by principal
    /// equality.
    /// </summary>
    [Fact]
    public async Task MoveToAsync_ReferenceTextAliases_ResolvePrincipalGroups()
    {
        // Arrange
        await using var tree = await ArrangeReferenceTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var source = ReferenceKey("lEaF");
        var target = ReferenceKey("oThEr");

        // Act
        await tree.Hierarchy.MoveToAsync(source, target, TestContext.Current.CancellationToken);

        // Assert
        await AssertLeafMovedAsync(tree, ReferenceKey, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Movement through aliases of a custom value converter resolves source and target groups by principal equality.
    /// </summary>
    [Fact]
    public async Task MoveToAsync_ValueTextAliases_ResolvePrincipalGroups()
    {
        // Arrange
        await using var tree = await ArrangeValueTreeAsync(cancellationToken: TestContext.Current.CancellationToken);

        var source = ValueKey("lEaF");
        var target = ValueKey("oThEr");

        // Act
        await tree.Hierarchy.MoveToAsync(source, target, TestContext.Current.CancellationToken);

        // Assert
        await AssertLeafMovedAsync(tree, ValueKey, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Movement through aliases of an explicit built-in enum converter resolves source and target groups by principal
    /// equality.
    /// </summary>
    [Fact]
    public async Task MoveToAsync_ExplicitEnumTextAliases_ResolvePrincipalGroups()
    {
        // Arrange
        await using var tree = await ArrangeExplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var source = EnumKey("lEaF");
        var target = EnumKey("oThEr");

        // Act
        await tree.Hierarchy.MoveToAsync(source, target, TestContext.Current.CancellationToken);

        // Assert
        await AssertLeafMovedAsync(tree, EnumKey, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Movement through aliases of an implicit enum conversion resolves source and target groups by principal equality.
    /// </summary>
    [Fact]
    public async Task MoveToAsync_ImplicitEnumTextAliases_ResolvePrincipalGroups()
    {
        // Arrange
        await using var tree = await ArrangeImplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var source = EnumKey("lEaF");
        var target = EnumKey("oThEr");

        // Act
        await tree.Hierarchy.MoveToAsync(source, target, TestContext.Current.CancellationToken);

        // Assert
        await AssertLeafMovedAsync(tree, EnumKey, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// A managed alias change of a custom reference converter keeps descendants and refreshes unchanged tracked rows.
    /// </summary>
    [Fact]
    public async Task SaveNestedSetChangesAsync_ReferenceTextAliasReparent_RefreshesTrackedRows()
    {
        // Arrange
        await using var tree = await ArrangeReferenceTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var tracked = await ArrangeTrackedReparentAsync(
            tree,
            ReferenceKey,
            ReferenceParent,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await tree.Context.SaveNestedSetChangesAsync(
            true,
            token => tree.Context.SaveChangesAsync(false, token),
            TestContext.Current.CancellationToken);

        // Assert
        await AssertManagedReparentAsync(
            tree,
            ReferenceKey,
            tracked,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// A managed alias change of a custom value converter keeps descendants and refreshes unchanged tracked rows.
    /// </summary>
    [Fact]
    public async Task SaveNestedSetChangesAsync_ValueTextAliasReparent_RefreshesTrackedRows()
    {
        // Arrange
        await using var tree = await ArrangeValueTreeAsync(cancellationToken: TestContext.Current.CancellationToken);

        var tracked = await ArrangeTrackedReparentAsync(
            tree,
            ValueKey,
            ValueParent,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await tree.Context.SaveNestedSetChangesAsync(
            true,
            token => tree.Context.SaveChangesAsync(false, token),
            TestContext.Current.CancellationToken);

        // Assert
        await AssertManagedReparentAsync(
            tree,
            ValueKey,
            tracked,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// A managed alias change of an explicit built-in enum converter keeps descendants and refreshes unchanged tracked
    /// rows.
    /// </summary>
    [Fact]
    public async Task SaveNestedSetChangesAsync_ExplicitEnumTextAliasReparent_RefreshesTrackedRows()
    {
        // Arrange
        await using var tree = await ArrangeExplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var tracked = await ArrangeTrackedReparentAsync(
            tree,
            EnumKey,
            EnumParent,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await tree.Context.SaveNestedSetChangesAsync(
            true,
            token => tree.Context.SaveChangesAsync(false, token),
            TestContext.Current.CancellationToken);

        // Assert
        await AssertManagedReparentAsync(
            tree,
            EnumKey,
            tracked,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// A managed alias change of an implicit enum conversion keeps descendants and refreshes unchanged tracked rows.
    /// </summary>
    [Fact]
    public async Task SaveNestedSetChangesAsync_ImplicitEnumTextAliasReparent_RefreshesTrackedRows()
    {
        // Arrange
        await using var tree = await ArrangeImplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var tracked = await ArrangeTrackedReparentAsync(
            tree,
            EnumKey,
            EnumParent,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await tree.Context.SaveNestedSetChangesAsync(
            true,
            token => tree.Context.SaveChangesAsync(false, token),
            TestContext.Current.CancellationToken);

        // Assert
        await AssertManagedReparentAsync(
            tree,
            EnumKey,
            tracked,
            cancellationToken: TestContext.Current.CancellationToken);
    }
}

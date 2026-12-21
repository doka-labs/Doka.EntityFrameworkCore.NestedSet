namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Verifies the sibling reorderer's boundaries that no public operation reaches.</summary>
public sealed class SiblingReordererTests
{
    /// <summary>An empty sibling group needs no write and reports no changed range.</summary>
    [Fact]
    public async Task ReorderAsync_EmptySiblingGroup_ReportsNoChange()
    {
        // Arrange
        await using var context = CreateContext();
        var reorderer = CreateReorderer(context);

        // Act
        var changed = await reorderer.ReorderAsync(
            Array.Empty<NestedSetNode<int>>(),
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Empty(changed);
    }

    /// <summary>Reading a sibling group in rule order requires a configured ordering rule.</summary>
    [Fact]
    public async Task ReorderAsync_HierarchyWithoutOrdering_RejectsSiblingGroup()
    {
        // Arrange
        await using var context = CreateContext();
        var reorderer = CreateReorderer(context);

        // Act
        var error = await Record.ExceptionAsync(() => reorderer.ReorderAsync(
            default(NestedSetParent<int>),
            TestContext.Current.CancellationToken));

        // Assert
        Assert.Equal(
            "A sibling ordering rule is required.",
            Assert.IsType<InvalidOperationException>(error).Message);
    }

    /// <summary>Creates a context whose tree hierarchy has no ordering rule.</summary>
    private static TreeContext CreateContext() => new(
        new DbContextOptionsBuilder<TreeContext>()
            .UseSqlite("Data Source=:memory:", provider => provider.UseNestedSets())
            .Options);

    /// <summary>Binds a reorderer to one tree of the context's hierarchy.</summary>
    /// <param name="context">The context that owns the hierarchy model.</param>
    private static NestedSetSiblingReorderer<TreeNode, int, Guid, int> CreateReorderer(
        TreeContext context
    ) => new(
        new NestedSetStore<TreeNode, int, Guid, int>(
            context,
            context.Model.FindEntityType(typeof(TreeNode))!,
            1,
            Guid.Empty));
}

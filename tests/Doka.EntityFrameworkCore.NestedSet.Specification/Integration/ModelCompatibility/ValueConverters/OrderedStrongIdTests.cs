namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Verifies bounded automatic reorder batches for converted NodeKeys.</summary>
[Collection("Model compatibility")]
public abstract class OrderedStrongIdTests : ProviderTest
{
    private readonly ModelCompatibilityDatabase _fixture;

    /// <summary>Shares one provider database with the other mapping-compatibility tests.</summary>
    protected OrderedStrongIdTests(
        IProviderFixture<ModelCompatibilityDatabase> fixture
    ) : base(fixture)
    {
        _fixture = fixture.Value;
    }

    /// <summary>Strict reorder handles more converted keys than SQL Server accepts as scalar parameters.</summary>
    [Fact]
    public async Task SaveNestedSetChangesAsync_StrictReorder_BatchesManyConvertedKeys()
    {
        // Arrange
        const int children = 2200;
        await using var context = await _fixture.CreateContextAsync<StrictStrongIdContext>(
            Engine,
            static options => new StrictStrongIdContext(options),
            cancellationToken: TestContext.Current.CancellationToken);

        var treeId = await SeedAsync(context, 1, children, cancellationToken: TestContext.Current.CancellationToken);
        var tracked = await RenameReversedAsync(
            context,
            treeId,
            1,
            children,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await context.SaveNestedSetChangesAsync(
            true,
            token => context.SaveChangesAsync(false, token),
            CancellationToken.None);

        // Assert
        await AssertReversedAsync(
            context,
            treeId,
            tracked,
            1,
            children,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Manual-placement reorder keeps rule order when one tree's changes span key batches.</summary>
    [Fact]
    public async Task SaveNestedSetChangesAsync_PlacedReorder_KeepsRuleOrderAcrossKeyBatches()
    {
        // Arrange
        await using var context = await _fixture.CreateContextAsync<PlacedStrongIdContext>(
            Engine,
            static options => new PlacedStrongIdContext(options),
            cancellationToken: TestContext.Current.CancellationToken);

        // WHY: Both trees need more than one key batch in total; each placement depends on the rule
        // predecessor, so a wrong order across batches leaves a node after the wrong sibling.
        var small = await SeedAsync(context, 1, 40, cancellationToken: TestContext.Current.CancellationToken);
        var large = await SeedAsync(context, 1000, 150, cancellationToken: TestContext.Current.CancellationToken);
        var smallNodes = await RenameReversedAsync(
            context,
            small,
            1,
            40,
            cancellationToken: TestContext.Current.CancellationToken);

        var largeNodes = await RenameReversedAsync(
            context,
            large,
            1000,
            150,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await context.SaveNestedSetChangesAsync(
            true,
            token => context.SaveChangesAsync(false, token),
            CancellationToken.None);

        // Assert
        await AssertReversedAsync(
            context,
            small,
            smallNodes,
            1,
            40,
            cancellationToken: TestContext.Current.CancellationToken);

        await AssertReversedAsync(
            context,
            large,
            largeNodes,
            1000,
            150,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Stores one root and its children in ascending rule order with precomputed bounds.</summary>
    /// <param name="context">The context that runs the database work.</param>
    /// <param name="root">The key of the root; children use the following keys.</param>
    /// <param name="children">The number of children below the root.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    private static async Task<Guid> SeedAsync(
        DbContext context,
        int root,
        int children,
        CancellationToken cancellationToken
    )
    {
        var treeId = Guid.NewGuid();
        context.Add(
            new OrderedStrongIdNode
            {
                Id = new StrongNodeId(root),
                TreeId = treeId,
                Name = "root",
                Left = 1,
                Right = 2L * children + 2,
            });

        for (var index = 0; index < children; index++)
        {
            context.Add(
                new OrderedStrongIdNode
                {
                    Id = new StrongNodeId(root + 1 + index),
                    TreeId = treeId,
                    ParentId = new StrongNodeId(root),
                    Name = $"n{index:D4}",
                    Left = 2L * index + 2,
                    Right = 2L * index + 3,
                    Depth = 1,
                    Position = index,
                });
        }

        await context.SavePrecomputedHierarchyAsync(cancellationToken);
        context.ChangeTracker.Clear();

        return treeId;
    }

    /// <summary>Tracks every child and renames it so the configured rule reverses the sibling order.</summary>
    /// <param name="context">The context that runs the database work.</param>
    /// <param name="treeId">The stable identity of the tree.</param>
    /// <param name="root">The key of the root.</param>
    /// <param name="children">The number of children whose names are reversed.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    private static async Task<OrderedStrongIdNode[]> RenameReversedAsync(
        DbContext context,
        Guid treeId,
        int root,
        int children,
        CancellationToken cancellationToken
    )
    {
        var tracked = await context
            .Set<OrderedStrongIdNode>()
            .Where(node => node.TreeId == treeId && node.Depth == 1)
            .ToArrayAsync(cancellationToken);

        foreach (var node in tracked)
        {
            node.Name = $"r{children + root - node.Id.Value:D4}";
        }

        return tracked;
    }

    /// <summary>Checks persisted order, refreshed tracked coordinates, and full tree validity.</summary>
    /// <param name="context">The context that runs the database work.</param>
    /// <param name="treeId">The stable identity of the tree.</param>
    /// <param name="tracked">The tracked children whose order is checked as well.</param>
    /// <param name="root">The key of the root.</param>
    /// <param name="children">The number of children below the root.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    private static async Task AssertReversedAsync(
        DbContext context,
        Guid treeId,
        OrderedStrongIdNode[] tracked,
        int root,
        int children,
        CancellationToken cancellationToken
    )
    {
        var ordered = await context
            .Set<OrderedStrongIdNode>()
            .AsNoTracking()
            .Where(node => node.TreeId == treeId && node.Depth == 1)
            .OrderBy(node => node.Left)
            .Select(node => node.Id)
            .ToArrayAsync(cancellationToken);

        Assert.Equal(
            Enumerable
                .Range(root + 1, children)
                .Reverse()
                .Select(value => new StrongNodeId(value)),
            ordered);

        Assert.All(
            tracked,
            node =>
            {
                var position = (long)children + root - node.Id.Value;
                Assert.Equal((2 * position + 2, 2 * position + 3, position), (node.Left, node.Right, node.Position));
            });

        var report = await context
            .NestedSet<OrderedStrongIdNode>()
            .InTree(treeId)
            .ValidateAsync(NestedSetValidationLevel.Full, cancellationToken);

        Assert.True(report.IsValid);
    }
}

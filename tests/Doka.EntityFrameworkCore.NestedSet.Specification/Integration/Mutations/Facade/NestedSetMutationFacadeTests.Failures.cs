namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class NestedSetMutationFacadeTests
{
    /// <summary>DeleteAsync rejects a root without changing the tree.</summary>
    [Fact]
    public async Task DeleteAsync_Delete_RejectsRoot()
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var context = database.CreateContext();
        var hierarchy = context
            .NestedSet<TreeNode>()
            .ForScope(7);

        await hierarchy.InsertRootAsync(new TreeNode { NodeId = 1 }, s_firstTree, CancellationToken.None);

        // Act
        var error = await Assert.ThrowsAsync<NestedSetException>(() => hierarchy.DeleteAsync(
            1,
            CancellationToken.None));

        // Assert
        Assert.Equal(NestedSetErrorCode.OperationRejected, error.Code);
        Assert.Equal(
            1,
            await context
                .Set<TreeNode>()
                .CountAsync(CancellationToken.None));
    }

    /// <summary>A pre-canceled root insertion writes neither a registry identity nor a node.</summary>
    [Fact]
    public async Task InsertRootAsync_PreCanceledRootInsertion_WritesNothing()
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var context = database.CreateContext();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        // Act
        var error = await Record.ExceptionAsync(() => context
            .NestedSet<TreeNode>()
            .ForScope(7)
            .InsertRootAsync(new TreeNode { NodeId = 1 }, s_firstTree, cancellation.Token));

        // Assert
        Assert.IsAssignableFrom<OperationCanceledException>(error);
        Assert.Empty(
            await context
                .Set<TreeNode>()
                .ToArrayAsync(CancellationToken.None));
    }

    /// <summary>A missing insertion anchor is reported before any structural row changes.</summary>
    [Fact]
    public async Task InsertChildAsync_MissingInsertionAnchor_WritesNothing()
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var context = database.CreateContext();
        var hierarchy = context
            .NestedSet<TreeNode>()
            .ForScope(7);

        await hierarchy.InsertRootAsync(new TreeNode { NodeId = 1 }, s_firstTree, CancellationToken.None);

        // Act
        var error = await Assert.ThrowsAsync<NestedSetException>(() => hierarchy.InsertChildAsync(
            new TreeNode { NodeId = 2 },
            999,
            CancellationToken.None));

        var nodeIds = await context
            .Set<TreeNode>()
            .Select(node => node.NodeId)
            .ToArrayAsync(CancellationToken.None);

        // Assert
        Assert.Equal(NestedSetErrorCode.NodeNotFound, error.Code);
        Assert.Equal([1], nodeIds);
    }

    /// <summary>A subtree cannot move relative to itself or beneath one of its descendants.</summary>
    [Fact]
    public async Task MoveToAsync_CyclicMove_WritesNothing()
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var context = database.CreateContext();
        var hierarchy = context
            .NestedSet<TreeNode>()
            .ForScope(7);

        await hierarchy.InsertRootAsync(new TreeNode { NodeId = 1 }, s_firstTree, CancellationToken.None);
        await hierarchy.InsertChildAsync(new TreeNode { NodeId = 2 }, 1, CancellationToken.None);
        var before = await StructureAsync(context, cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var error = await Assert.ThrowsAsync<NestedSetException>(() => hierarchy.MoveToAsync(
            1,
            2,
            CancellationToken.None));

        // Assert
        Assert.Equal(NestedSetErrorCode.CycleDetected, error.Code);
        Assert.Equal(before, await StructureAsync(context, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Relative sibling moves reject a destination in another tree before changing either tree.</summary>
    [Fact]
    public async Task MoveBeforeAsync_RelativeMove_RejectsAnotherTree()
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var context = database.CreateContext();
        var hierarchy = context
            .NestedSet<TreeNode>()
            .ForScope(7);

        await hierarchy.InsertRootAsync(new TreeNode { NodeId = 1 }, s_firstTree, CancellationToken.None);
        await hierarchy.InsertChildAsync(new TreeNode { NodeId = 2 }, 1, CancellationToken.None);
        await hierarchy.InsertRootAsync(new TreeNode { NodeId = 10 }, s_secondTree, CancellationToken.None);
        var before = await StructureAsync(context, cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var error = await Assert.ThrowsAsync<NestedSetException>(()
            => hierarchy.MoveBeforeAsync(2, 10, CancellationToken.None));

        // Assert
        Assert.Equal(NestedSetErrorCode.OperationRejected, error.Code);
        Assert.Equal(before, await StructureAsync(context, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Detach rejects both active and retired destination identities before moving any row.</summary>
    [Fact]
    public async Task DetachAsTreeAsync_Detach_RejectsUnavailableTreeId()
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var context = database.CreateContext();
        var hierarchy = context
            .NestedSet<TreeNode>()
            .ForScope(7);

        await hierarchy.InsertRootAsync(new TreeNode { NodeId = 1 }, s_firstTree, CancellationToken.None);
        await hierarchy.InsertChildAsync(new TreeNode { NodeId = 2 }, 1, CancellationToken.None);
        await hierarchy.InsertRootAsync(new TreeNode { NodeId = 10 }, s_secondTree, CancellationToken.None);
        await hierarchy.DeleteTreeAsync(s_secondTree, CancellationToken.None);
        var before = await StructureAsync(context, cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var error = await Assert.ThrowsAsync<NestedSetException>(()
            => hierarchy.DetachAsTreeAsync(2, s_secondTree, CancellationToken.None));

        // Assert
        Assert.Equal(NestedSetErrorCode.TreeIdUnavailable, error.Code);
        Assert.Equal(before, await StructureAsync(context, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>A registry row with an unknown lifecycle value rejects the tree before any node changes.</summary>
    [Fact]
    public async Task InsertChildAsync_UnknownRegistryLifecycle_RejectsTree()
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var context = database.CreateContext();
        var hierarchy = context
            .NestedSet<TreeNode>()
            .ForScope(7);

        await hierarchy.InsertRootAsync(new TreeNode { NodeId = 1 }, s_firstTree, CancellationToken.None);
        var mapping = NestedSetTreeRegistryMapping.For(context.Model.FindEntityType(typeof(TreeNode))!);

        await context
            .Set<NestedSetTreeRegistry>(mapping.Registry.Name)
            .Where(row => EF.Property<int>(row, NestedSetTreeRegistryMetadata.Scope) == 7
                && EF.Property<Guid>(row, NestedSetTreeRegistryMetadata.TreeId) == s_firstTree)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    row => EF.Property<byte>(row, NestedSetTreeRegistryMetadata.Lifecycle),
                    (byte)2),
                CancellationToken.None);

        var before = await StructureAsync(context, cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var error = await Assert.ThrowsAsync<NestedSetException>(()
            => hierarchy.InsertChildAsync(new TreeNode { NodeId = 2 }, 1, CancellationToken.None));

        // Assert
        Assert.Equal(NestedSetErrorCode.InvalidStructure, error.Code);
        Assert.Equal(before, await StructureAsync(context, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Concurrent first writers reserve one TreeId exactly once.</summary>
    [Fact]
    public async Task CaptureAsync_ConcurrentDuplicateRoots_HaveOneWinner()
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var first = database.CreateContext();
        await using var second = database.CreateContext();
        var firstHierarchy = first
            .NestedSet<TreeNode>()
            .ForScope(7);

        var secondHierarchy = second
            .NestedSet<TreeNode>()
            .ForScope(7);

        // Act
        var outcomes = await Task.WhenAll(
            CaptureAsync(
                token => firstHierarchy.InsertRootAsync(new TreeNode { NodeId = 1 }, s_firstTree, token),
                cancellationToken: TestContext.Current.CancellationToken),
            CaptureAsync(
                token => secondHierarchy.InsertRootAsync(new TreeNode { NodeId = 2 }, s_firstTree, token),
                cancellationToken: TestContext.Current.CancellationToken));

        // Assert
        Assert.Single(outcomes, error => error is null);
        var failure = Assert.Single(outcomes, error => error is not null);
        Assert.Equal(
            NestedSetErrorCode.TreeIdUnavailable,
            Assert.IsType<NestedSetException>(failure)
                .Code);

        await using var verification = database.CreateContext();
        Assert.Equal(
            1,
            await verification
                .Set<TreeNode>()
                .CountAsync(CancellationToken.None));
    }

    /// <summary>Captures one concurrent operation outcome without obscuring its original exception.</summary>
    /// <param name="operation">The concurrent operation that receives the unchanged caller token.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    private static async Task<Exception?> CaptureAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await operation(cancellationToken);

            return null;
        }
        catch (Exception error)
        {
            return error;
        }
    }

    /// <summary>Reads only structural values in stable key order for rollback assertions.</summary>
    /// <param name="context">The context that runs the database work.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    private static Task<(int Id, Guid TreeId, int? Parent, long Left, long Right, int Depth, long Position)[]>
        StructureAsync(
            TreeContext context,
            CancellationToken cancellationToken
        ) => context
        .Set<TreeNode>()
        .AsNoTracking()
        .OrderBy(node => node.NodeId)

        // WHY: Expression trees cannot contain tuple literals (CS8143).
        // ReSharper disable once SimplifyTupleCreation
        .Select(node => new ValueTuple<int, Guid, int?, long, long, int, long>(
            node.NodeId,
            node.TreeId,
            node.Parent,
            node.Start,
            node.End,
            node.Depth,
            node.Position))
        .ToArrayAsync(cancellationToken);
}

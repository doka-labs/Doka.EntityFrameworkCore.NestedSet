namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SingleInsertGuardTests
{
    /// <summary>A callback identity collision retains the original EF error without claiming cleanup failed.</summary>
    /// <param name="callerTransaction">Whether the rejected insert must preserve a caller-owned transaction.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InsertRootAsync_IdentityCollision_PreservesTrackedRowAndReleasesInput(
        bool callerTransaction
    )
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var context = database.CreateContext();
        await using var transaction = callerTransaction
            ? await context.Database.BeginTransactionAsync(
                Engine == "Sqlite"
                    ? IsolationLevel.Serializable
                    : IsolationLevel.ReadCommitted,
                CancellationToken.None)
            : null;

        var marker = new UnrelatedRow { Id = 701 };
        var legitimate = NewAssignedSingleScalarInput(Guid.NewGuid());
        legitimate.NodeId = 102;
        legitimate.Tree = 1;
        legitimate.Parent = null;
        legitimate.Start = 1;
        legitimate.End = 2;
        legitimate.Depth = 0;
        legitimate.Position = 0;
        await context.AddAsync(marker, CancellationToken.None);
        await context.AddAsync(legitimate, CancellationToken.None);
        await context.SavePrecomputedHierarchyAsync(CancellationToken.None);

        var treeId = Guid.NewGuid();
        var input = NewAssignedSingleScalarInput(treeId);
        context.SavingChanges += (_, _) => input.NodeId = 102;

        // Act
        var error = await Record.ExceptionAsync(() => context
            .NestedSet<TreeNode>()
            .ForScope(1)
            .InsertRootAsync(input, Guid.Empty, TestContext.Current.CancellationToken));

        // Assert
        Assert.IsType<InvalidOperationException>(error, exactMatch: true);
        Assert.Equal(
            (101, 9, treeId, 8, 71L, 72L, 3, 4L),
            (input.NodeId, input.Tree, input.TreeId, input.Parent, input.Start, input.End, input.Depth,
                input.Position));

        Assert.False(ContextRegistrations.IsRegistered(context, input));
        Assert.Equal(
            2,
            context
                .ChangeTracker
                .Entries()
                .Count());

        Assert.Equal(
            EntityState.Unchanged,
            context.Entry(marker)
                .State);

        Assert.Equal(
            EntityState.Unchanged,
            context.Entry(legitimate)
                .State);

        Assert.Same(legitimate, await context.FindAsync<TreeNode>([102], CancellationToken.None));
        Assert.Null(await context.FindAsync<TreeNode>([101], CancellationToken.None));
        var saved = Assert.Single(
            await context
                .Set<TreeNode>()
                .AsNoTracking()
                .ToArrayAsync(CancellationToken.None));

        Assert.Equal((102, legitimate.TreeId, 1L, 2L), (saved.NodeId, saved.TreeId, saved.Start, saved.End));
        Assert.Equal(
            1,
            await context
                .Set<UnrelatedRow>()
                .CountAsync(CancellationToken.None));

        Assert.Same(transaction, context.Database.CurrentTransaction);
    }
}

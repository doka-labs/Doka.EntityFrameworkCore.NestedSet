namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SingleInsertGuardTests
{
    /// <summary>Early getter, snapshot, and foreign-navigation failures release the initial detached input.</summary>
    /// <param name="fault">Selects getter, snapshot, or populated non-owned navigation rejection.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task InsertRootAsync_RejectedSingleInitialization_ReleasesInputAndPreservesMarker(
        int fault
    )
    {
        // Arrange
        await using var database = new ModelCompatibilityDatabase();
        await using var context = await database.CreateContextAsync<SingleIdentityContext>(
            Engine,
            static options => new SingleIdentityContext(options),
            cancellationToken: TestContext.Current.CancellationToken);

        var marker = new UnrelatedRow { Id = 701 };
        await context.AddAsync(marker, CancellationToken.None);
        await context.SaveChangesAsync(CancellationToken.None);
        var treeId = Guid.NewGuid();
        var input = NewCustomInput(treeId);
        var failure = InjectSingleInitializationFault(input, fault);
        var details = input.Details;
        var foreign = input.Foreign ?? details.Foreign;

        // Act
        var error = await Record.ExceptionAsync(() => context
            .NestedSet<SingleIdentityNode>()
            .InsertRootAsync(input, Guid.Empty, TestContext.Current.CancellationToken));

        // Assert
        if (fault >= 2)
        {
            Assert.Equal(
                NestedSetErrorCode.InvalidContext,
                Assert.IsType<NestedSetException>(error)
                    .Code);
        }
        else
        {
            Assert.Same(failure, error);
        }

        Assert.Equal(
            (3, treeId, 8, 71L, 72L, 3, 4L),
            (input.Id.Value, input.TreeId, input.ParentId?.Value, input.Left, input.Right, input.Depth,
                input.Position));

        Assert.False(ContextRegistrations.IsRegistered(context, input));
        Assert.False(ContextRegistrations.IsRegistered(context, details));
        Assert.False(foreign is not null && ContextRegistrations.IsRegistered(context, foreign));
        Assert.Same(
            marker,
            Assert.Single(context.ChangeTracker.Entries())
                .Entity);

        Assert.Empty(
            await context
                .Set<SingleIdentityNode>()
                .AsNoTracking()
                .ToArrayAsync(CancellationToken.None));

        Assert.Equal(
            1,
            await context
                .Set<UnrelatedRow>()
                .CountAsync(CancellationToken.None));
    }
}

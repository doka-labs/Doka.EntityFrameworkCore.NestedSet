namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SingleInsertGuardTests
{
    /// <summary>Partial root and owned tracking failures release hidden references in a live context.</summary>
    /// <param name="owned">Whether the failure occurs while tracking the owned payload.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InsertRootAsync_RejectedSingleTracking_ReleasesInputReferences(
        bool owned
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
        var details = input.Details;
        var failure = new InvalidOperationException("Injected single insertion reference-retention probe.");
        context.ChangeTracker.Tracking += (_, args) =>
        {
            if (ReferenceEquals(
                    args.Entry.Entity,
                    owned
                        ? details
                        : input))
            {
                throw failure;
            }
        };

        // Act
        var error = await Record.ExceptionAsync(() => context
            .NestedSet<SingleIdentityNode>()
            .InsertRootAsync(input, Guid.Empty, TestContext.Current.CancellationToken));

        // Assert
        Assert.Same(failure, error);
        Assert.Equal(
            (3, treeId, 8, 71L, 72L, 3, 4L),
            (input.Id.Value, input.TreeId, input.ParentId?.Value, input.Left, input.Right, input.Depth,
                input.Position));

        Assert.False(ContextRegistrations.IsRegistered(context, input));
        Assert.False(ContextRegistrations.IsRegistered(context, details));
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

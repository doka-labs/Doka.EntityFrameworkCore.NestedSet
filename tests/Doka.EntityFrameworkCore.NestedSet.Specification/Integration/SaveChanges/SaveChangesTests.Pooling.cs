namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SaveChangesTests
{
    /// <summary>
    ///     Reuses the exact context instance after a successful save without stale save guards.
    /// </summary>
    [Fact]
    public async Task SaveChangesAsync_PooledContextAfterSuccessfulSave_ReusesCleanSaveIntegration()
    {
        // Arrange
        await using var setup = await _fixture.ResetAsync(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken,
            mode: "Strict");

        var callback = new SaveBoundaryCallback();
        using var cancellation = new CancellationTokenSource();
        var (factory, first) = await ArrangePooledSaveAsync(
            setup,
            callback,
            "Success",
            cancellation,
            cancellationToken: TestContext.Current.CancellationToken);

        var firstLease = first.ContextId.Lease;

        // Act
        var firstSaved = await first.SaveChangesAsync(cancellation.Token);
        await first.DisposeAsync();
        callback.OnSaving = null;
        await using var second = await factory.CreateDbContextAsync(CancellationToken.None);
        var initiallyTracked = second
            .ChangeTracker
            .Entries()
            .Count();

        var secondNode = await second
            .Set<OrderingNode>()
            .SingleAsync(value => value.Id == 2, CancellationToken.None);

        secondNode.Name = "Aardvark";
        var saved = await second.SaveChangesAsync(CancellationToken.None);

        // Assert
        Assert.True(firstSaved > 0);
        Assert.Same(first, second);
        Assert.True(second.ContextId.Lease > firstLease);
        Assert.Equal(0, initiallyTracked);
        Assert.Equal(1, saved);
        await AssertPooledSaveAppliedAsync(setup, second, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Reuses the exact context instance after a failed or canceled save without stale save guards.
    /// </summary>
    /// <param name="outcome">The failure or cancellation raised by the first save's callback.</param>
    /// <param name="expected">The exception type the first save surfaces.</param>
    [Theory]
    [InlineData("Failure", typeof(SaveBoundaryTransientException))]
    [InlineData("Canceled", typeof(OperationCanceledException))]
    public async Task SaveChangesAsync_PooledContextAfterFailedSave_ReusesCleanSaveIntegration(
        string outcome,
        Type expected
    )
    {
        // Arrange
        await using var setup = await _fixture.ResetAsync(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken,
            mode: "Strict");

        var callback = new SaveBoundaryCallback();
        using var cancellation = new CancellationTokenSource();
        var (factory, first) = await ArrangePooledSaveAsync(
            setup,
            callback,
            outcome,
            cancellation,
            cancellationToken: TestContext.Current.CancellationToken);

        var firstLease = first.ContextId.Lease;

        // Act
        var firstFailure = await Record.ExceptionAsync(() => first.SaveChangesAsync(cancellation.Token));
        await first.DisposeAsync();
        callback.OnSaving = null;
        await using var second = await factory.CreateDbContextAsync(CancellationToken.None);
        var initiallyTracked = second
            .ChangeTracker
            .Entries()
            .Count();

        var secondNode = await second
            .Set<OrderingNode>()
            .SingleAsync(value => value.Id == 2, CancellationToken.None);

        secondNode.Name = "Aardvark";
        var saved = await second.SaveChangesAsync(CancellationToken.None);

        // Assert
        Assert.IsAssignableFrom(expected, firstFailure);
        Assert.Same(first, second);
        Assert.True(second.ContextId.Lease > firstLease);
        Assert.Equal(0, initiallyTracked);
        Assert.Equal(1, saved);
        await AssertPooledSaveAppliedAsync(setup, second, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Seeds the strict fixture, leases the pooled context and changes one name whose save the callback
    ///     completes, fails, or cancels.
    /// </summary>
    /// <param name="setup">The context of the reset strict fixture.</param>
    /// <param name="callback">The save callback of the pooled contexts.</param>
    /// <param name="outcome">Whether the first save succeeds, fails, or is canceled.</param>
    /// <param name="cancellation">The source canceled by the callback of a canceled save.</param>
    /// <param name="cancellationToken">The caller's token for setup work.</param>
    /// <returns>The pool of size one and the first leased context with its pending change.</returns>
    private static async Task<(PooledDbContextFactory<SaveBoundaryContext> Factory, SaveBoundaryContext First)>
        ArrangePooledSaveAsync(
            OrderingContext setup,
            SaveBoundaryCallback callback,
            string outcome,
            CancellationTokenSource cancellation,
            CancellationToken cancellationToken
        )
    {
        await SeedAsync(setup, cancellationToken: cancellationToken);
        var factory = new PooledDbContextFactory<SaveBoundaryContext>(
            SaveBoundaryTestSupport.Options(setup, callback)
                .Options,
            poolSize: 1);

        var first = await factory.CreateDbContextAsync(CancellationToken.None);
        var node = await first
            .Set<OrderingNode>()
            .SingleAsync(value => value.Id == 1, CancellationToken.None);

        node.Name = "Zulu";
        callback.OnSaving = _ =>
        {
            if (outcome == "Failure")
            {
                throw new SaveBoundaryTransientException();
            }

            if (outcome == "Canceled")
            {
                // WHY: The synchronous callback must cancel before control returns to the save boundary.
                // ReSharper disable once MethodHasAsyncOverload
                cancellation.Cancel();
                cancellation.Token.ThrowIfCancellationRequested();
            }
        };

        return (factory, first);
    }

    /// <summary>Asserts the second save's sibling order and a valid persisted tree.</summary>
    /// <param name="setup">The context of the strict fixture.</param>
    /// <param name="second">The reused pooled context.</param>
    /// <param name="cancellationToken">The caller's token for the read-only verification.</param>
    private static async Task AssertPooledSaveAppliedAsync(
        OrderingContext setup,
        SaveBoundaryContext second,
        CancellationToken cancellationToken
    )
    {
        var children = await second
            .NestedSet<OrderingNode>()
            .ForScope(1)
            .ChildrenOf(10)
            .Select(value => value.Id)
            .ToArrayAsync(cancellationToken);

        await using var verification = new SaveBoundaryContext(
            SaveBoundaryTestSupport.Options(setup)
                .Options);

        var errors = await verification
            .NestedSet<OrderingNode>()
            .ForScope(1)
            .InTree(s_treeId)
            .ValidateAsync(NestedSetValidationLevel.Full, cancellationToken);

        Assert.Equal([2, 1], children);
        Assert.Empty(errors.Issues);
    }
}

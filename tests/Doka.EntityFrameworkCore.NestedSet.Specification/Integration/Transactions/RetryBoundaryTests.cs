using DatabaseIsolationLevel = System.Data.IsolationLevel;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Guards mutation boundaries against configured and already executing EF retry strategies.</summary>
public abstract partial class RetryBoundaryTests : ProviderTest
{
    private readonly OrderingFixture _fixture;

    /// <summary>Creates cases over the existing real-provider ordering fixture.</summary>
    protected RetryBoundaryTests(
        IProviderFixture<OrderingFixture> fixture
    ) : base(fixture)
    {
        _fixture = fixture.Value;
    }

    /// <summary>Rejects replayable service work before any SQL or owned transaction begins.</summary>
    [Theory]
    [InlineData("direct")]
    [InlineData("outer")]
    [InlineData("external")]
    public async Task InsertRootAsync_ServiceMutation_RejectsConfiguredAndOuterRetries(
        string mode
    )
    {
        // Arrange
        await using var setup = await _fixture.ResetAsync(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken,
            mode: "Strict");

        await using var services = RetryBoundaryServices.Create(Engine);
        var commands = new EnterpriseProbe();
        var transactions = new RetryBoundaryTransactionProbe();
        await using var context = Create(
            setup,
            mode == "external"
                ? null
                : services,
            commands,
            transactions);

        await using var outer = Create(setup, services);
        var tree = context
            .NestedSet<OrderingNode>()
            .ForScope(1);

        var strategy = (mode == "external"
            ? outer
            : context).Database.CreateExecutionStrategy();

        // Act
        var failure = await Record.ExceptionAsync(() => mode == "direct"
            ? tree.InsertRootAsync(
                new OrderingNode
                {
                    Id = 1,
                    Name = "Alpha",
                },
                Guid.Empty,
                CancellationToken.None)
            : strategy.ExecuteAsync(
                token => tree.InsertRootAsync(
                    new OrderingNode
                    {
                        Id = 1,
                        Name = "Alpha",
                    },
                    Guid.Empty,
                    token),
                CancellationToken.None));

        // Assert
        Assert.Equal(
            NestedSetErrorCode.InvalidTransaction,
            Assert.IsType<NestedSetException>(failure)
                .Code);

        Assert.Empty(commands.Commands);
        Assert.Equal(0, transactions.Starts);
        Assert.Null(context.Database.CurrentTransaction);
        Assert.Empty(
            await setup
                .Set<OrderingNode>()
                .ToArrayAsync(CancellationToken.None));
    }

    /// <summary>
    ///     Preserves pending order changes while rejecting replay before scope reads, locks, or payload SQL.
    /// </summary>
    [Theory]
    [InlineData("direct", true)]
    [InlineData("direct", false)]
    [InlineData("outer", true)]
    [InlineData("outer", false)]
    [InlineData("external", true)]
    [InlineData("external", false)]
    public async Task SaveChangesAsync_OrderedSave_RejectsConfiguredAndOuterRetriesWithoutAcceptingChanges(
        string mode,
        bool acceptChanges
    )
    {
        // Arrange
        await using var setup = await _fixture.ResetAsync(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken,
            mode: "Strict");

        await SeedAsync(setup, cancellationToken: TestContext.Current.CancellationToken);
        await using var services = RetryBoundaryServices.Create(Engine);
        var commands = new EnterpriseProbe();
        var transactions = new RetryBoundaryTransactionProbe();
        await using var context = Create(
            setup,
            mode == "external"
                ? null
                : services,
            commands,
            transactions);

        await using var outer = Create(setup, services);
        var renamed = await context
            .Set<OrderingNode>()
            .SingleAsync(row => row.Id == 1, CancellationToken.None);

        renamed.Name = "Zulu";
        commands.Commands.Clear();
        var strategy = (mode == "external"
            ? outer
            : context).Database.CreateExecutionStrategy();

        // Act
        var failure = await Record.ExceptionAsync(() => mode == "direct"
            ? context.SaveChangesAsync(acceptChanges, CancellationToken.None)

            // WHY: The test awaits the execution strategy, which runs the delegate, before the context is disposed.
            // ReSharper disable once AccessToDisposedClosure
            : strategy.ExecuteAsync(token => context.SaveChangesAsync(acceptChanges, token), CancellationToken.None));

        // Assert
        Assert.Equal(
            NestedSetErrorCode.InvalidTransaction,
            Assert.IsType<NestedSetException>(failure)
                .Code);

        Assert.Empty(commands.Commands);
        Assert.Equal(0, transactions.Starts);
        Assert.Equal(
            EntityState.Modified,
            context.Entry(renamed)
                .State);

        Assert.Equal("Zulu", renamed.Name);
        Assert.Equal(
            "Alpha",
            context
                .Entry(renamed)
                .Property(row => row.Name)
                .OriginalValue);

        Assert.Equal(
            "Alpha",
            await setup
                .Set<OrderingNode>()
                .Where(row => row.Id == 1)
                .Select(row => row.Name)
                .SingleAsync(CancellationToken.None));
    }

    /// <summary>
    ///     Leaves native outer-strategy retry intact when the save contains no hierarchy ordering changes.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_OuterStrategyStill_RetriesAnUnrelatedSave()
    {
        // Arrange
        await using var setup = await _fixture.ResetAsync(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken,
            mode: "Strict");

        await using var services = RetryBoundaryServices.Create(Engine);
        var probe = new SaveBoundaryProbe { FailNextPayload = true };
        await using var context = Create(setup, services, probe);
        await context.AddAsync(
            new OrderingMarker
            {
                Id = 1,
                Value = "ordinary",
            },
            CancellationToken.None);

        var strategy = context.Database.CreateExecutionStrategy();

        // Act
        var saved = await strategy.ExecuteAsync(context.SaveChangesAsync, CancellationToken.None);

        // Assert
        Assert.Equal(1, saved);
        Assert.Equal(2, probe.PayloadCommands);
        Assert.Equal(0, probe.LockCommands);
        Assert.Equal(
            "ordinary",
            await setup
                .Set<OrderingMarker>()
                .Select(row => row.Value)
                .SingleAsync(CancellationToken.None));
    }

    /// <summary>An outer EF strategy with no retries remains safe for a hierarchy operation.</summary>
    [Fact]
    public async Task ExecuteAsync_NonRetryingOuterStrategy_AllowsHierarchyWrites()
    {
        // Arrange
        await using var setup = await _fixture.ResetAsync(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken,
            mode: "Strict");

        await using var context = Create(setup, null);
        var strategy = new RetryBoundaryNonRetryStrategy(context);
        var tree = context
            .NestedSet<OrderingNode>()
            .ForScope(1);

        // Act
        await strategy.ExecuteAsync(
            token => tree.InsertRootAsync(
                new OrderingNode
                {
                    Id = 1,
                    Name = "Alpha",
                },
                Guid.Empty,
                token),
            CancellationToken.None);

        // Assert
        Assert.Equal(
            1,
            await setup
                .Set<OrderingNode>()
                .CountAsync(CancellationToken.None));

        Assert.Empty(
            (await setup
                .NestedSet<OrderingNode>()
                .ForScope(1)
                .InTree(Guid.Empty)
                .ValidateAsync(NestedSetValidationLevel.Full, CancellationToken.None)).Issues);
    }

    /// <summary>Replays hierarchy and domain writes through one application-owned transaction boundary.</summary>
    [Fact]
    public async Task ExecuteAsync_RetryingUnit_UsesCallerTransactionForHierarchyAndDomainWrites()
    {
        // Arrange
        await using var setup = await _fixture.ResetAsync(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken,
            mode: "Strict");

        await using var services = RetryBoundaryServices.Create(Engine);
        await using var strategyContext = Create(setup, services);
        var strategy = strategyContext.Database.CreateExecutionStrategy();
        var attempts = 0;
        var retainedOwnership = false;

        // Act
        await strategy.ExecuteAsync(
            async token =>
            {
                attempts++;
                await using var context = Create(setup, services);
                await using var transaction = await context.Database.BeginTransactionAsync(
                    Engine == "Sqlite"
                        ? DatabaseIsolationLevel.Serializable
                        : DatabaseIsolationLevel.ReadCommitted,
                    token);

                var tree = context
                    .NestedSet<OrderingNode>()
                    .ForScope(1);

                await tree.InsertRootAsync(
                    new OrderingNode
                    {
                        Id = 1,
                        Name = "Alpha",
                    },
                    Guid.Empty,
                    token);

                await context.AddAsync(
                    new OrderingMarker
                    {
                        Id = 1,
                        Value = "atomic domain write",
                    },
                    token);

                await context.SaveChangesAsync(token);
                retainedOwnership = ReferenceEquals(transaction, context.Database.CurrentTransaction);

                if (attempts == 1)
                {
                    // WHY: The deterministic transient failure proves the complete delegate, including its transaction,
                    // is replayed. A failure inside an individual nested-set command would test the wrong retry
                    // boundary.
                    throw new SaveBoundaryTransientException();
                }

                await transaction.CommitAsync(token);
            },
            CancellationToken.None);

        // Assert
        Assert.Equal(2, attempts);
        Assert.True(retainedOwnership);
        Assert.Equal(
            "Alpha",
            await setup
                .Set<OrderingNode>()
                .Select(node => node.Name)
                .SingleAsync(CancellationToken.None));

        Assert.Equal(
            "atomic domain write",
            await setup
                .Set<OrderingMarker>()
                .Select(marker => marker.Value)
                .SingleAsync(CancellationToken.None));
    }
}

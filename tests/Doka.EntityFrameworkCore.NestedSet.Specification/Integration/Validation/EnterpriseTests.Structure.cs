namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class EnterpriseTests
{
    /// <summary>Verifies that structural operations never materialize or select application payload.</summary>
    /// <param name="operation">The single structural operation to observe.</param>
    /// <returns>A task that completes after the materialization and SQL projection checks.</returns>
    [Theory]
    [InlineData("Move")]
    [InlineData("Validate")]
    [InlineData("Rebuild")]
    public async Task ApplyStructuralOperationAsync_StructuralOperations_DoNotReadPayload(
        string operation
    )
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var setup = database.CreateContext();
        await EnterpriseForestTestSupport.SeedForestAsync(
            setup,
            EnterpriseForestTestSupport.CreateForest(3),
            cancellationToken: TestContext.Current.CancellationToken,
            corrupt: false);

        var probe = new EnterpriseProbe();
        await using var context = database.CreateContext((IInterceptor)probe);
        var tree = context
            .NestedSet<TreeNode>()
            .ForScope(1);

        // Act
        await ApplyStructuralOperationAsync(tree, operation, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(0, probe.MaterializedNodes);
        Assert.DoesNotContain(
            probe.Commands,
            command => command.Contains("Payload", StringComparison.OrdinalIgnoreCase));

        Assert.NotEmpty(probe.Commands);
        Assert.Empty(context.ChangeTracker.Entries());
        await using var verification = database.CreateContext();
        Assert.All(
            await verification
                .Set<TreeNode>()
                .ToListAsync(CancellationToken.None),
            node => Assert.Equal(4096, node.Payload!.Length));
    }

    /// <summary>Verifies that an already valid forest incurs no hierarchy UPDATE commands.</summary>
    /// <returns>A task that completes after command and persisted-state checks.</returns>
    [Fact]
    public async Task RebuildAsync_ValidRebuild_DoesNotWriteNodes()
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        var expected = EnterpriseForestTestSupport.CreateForest(129);
        await using var setup = database.CreateContext();
        await EnterpriseForestTestSupport.SeedForestAsync(
            setup,
            expected,
            cancellationToken: TestContext.Current.CancellationToken,
            corrupt: false);

        var registryBefore = await RegistryStateAsync(setup, cancellationToken: TestContext.Current.CancellationToken);
        var probe = new EnterpriseProbe();
        await using var context = database.CreateContext((IInterceptor)probe);
        var tree = context
            .NestedSet<TreeNode>()
            .ForScope(1);

        // Act
        await tree
            .InTree(Guid.Empty)
            .RebuildAsync(CancellationToken.None);

        // Assert
        Assert.Equal(0, probe.NodeUpdates);
        Assert.Equal(0, probe.MaterializedNodes);
        await using var verification = database.CreateContext();
        Assert.Equal(
            Snapshot(expected),
            await SnapshotAsync(verification, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(
            registryBefore with { Revision = registryBefore.Revision + 1 },
            await RegistryStateAsync(verification, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Verifies bounded repair batches at the first size requiring a third batch.</summary>
    /// <returns>A task that completes after repair correctness and SQL-size checks.</returns>
    [Fact]
    public async Task RebuildAsync_Rebuild_Repairs129NodesInThreeBoundedCommands()
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        var expected = EnterpriseForestTestSupport.CreateForest(129);
        await using var setup = database.CreateContext();
        await EnterpriseForestTestSupport.SeedForestAsync(
            setup,
            expected,
            cancellationToken: TestContext.Current.CancellationToken,
            corrupt: true);

        var registryBefore = await RegistryStateAsync(setup, cancellationToken: TestContext.Current.CancellationToken);
        var probe = new EnterpriseProbe();
        await using var context = database.CreateContext((IInterceptor)probe);
        var tree = context
            .NestedSet<TreeNode>()
            .ForScope(1);

        // Act
        await tree
            .InTree(Guid.Empty)
            .RebuildAsync(CancellationToken.None);

        // Assert
        Assert.Equal(3, probe.NodeUpdates);
        Assert.Equal(3, probe.CompletedNodeUpdates);
        Assert.InRange(probe.MaximumUpdateParameters, 1, 577);
        Assert.Equal(0, probe.MaterializedNodes);
        await using var verification = database.CreateContext();
        Assert.Equal(
            Snapshot(expected),
            await SnapshotAsync(verification, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(
            registryBefore with { Revision = registryBefore.Revision + 1 },
            await RegistryStateAsync(verification, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Verifies that a second-batch failure rolls back the repair already persisted by batch one.</summary>
    /// <returns>A task that completes after checking the original corrupted snapshot.</returns>
    [Fact]
    public async Task RebuildAsync_RepairFailure_RollsBackCompletedFirstBatch()
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var setup = database.CreateContext();
        await EnterpriseForestTestSupport.SeedForestAsync(
            setup,
            EnterpriseForestTestSupport.CreateForest(129),
            cancellationToken: TestContext.Current.CancellationToken,
            corrupt: true);

        var before = await SnapshotAsync(setup, cancellationToken: TestContext.Current.CancellationToken);
        var registryBefore = await RegistryStateAsync(setup, cancellationToken: TestContext.Current.CancellationToken);
        var probe = new EnterpriseProbe { FailSecondNodeUpdate = true };
        await using var context = database.CreateContext((IInterceptor)probe);
        var tree = context
            .NestedSet<TreeNode>()
            .ForScope(1);

        // Act
        var exception = await Record.ExceptionAsync(() => tree
            .InTree(Guid.Empty)
            .RebuildAsync(CancellationToken.None));

        // Assert
        Assert.IsType<InjectedCommandException>(exception);
        Assert.Equal(1, probe.CompletedNodeUpdates);
        Assert.Null(context.Database.CurrentTransaction);
        await using var verification = database.CreateContext();
        Assert.Equal(
            before,
            await SnapshotAsync(verification, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(
            registryBefore,
            await RegistryStateAsync(verification, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Verifies that cancellation at a repair boundary rolls back an executed earlier batch.</summary>
    /// <returns>A task that completes after checking atomic cancellation.</returns>
    [Fact]
    public async Task RebuildAsync_RepairCancellation_RollsBackCompletedFirstBatch()
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var setup = database.CreateContext();
        await EnterpriseForestTestSupport.SeedForestAsync(
            setup,
            EnterpriseForestTestSupport.CreateForest(129),
            cancellationToken: TestContext.Current.CancellationToken,
            corrupt: true);

        var before = await SnapshotAsync(setup, cancellationToken: TestContext.Current.CancellationToken);
        var registryBefore = await RegistryStateAsync(setup, cancellationToken: TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        var probe = new EnterpriseProbe { CancelSecondNodeUpdate = cancellation };
        await using var context = database.CreateContext((IInterceptor)probe);
        var tree = context
            .NestedSet<TreeNode>()
            .ForScope(1);

        // Act
        var exception = await Record.ExceptionAsync(() => tree
            .InTree(Guid.Empty)
            .RebuildAsync(cancellation.Token));

        // Assert
        Assert.IsAssignableFrom<OperationCanceledException>(exception);
        Assert.Equal(1, probe.CompletedNodeUpdates);
        Assert.Null(context.Database.CurrentTransaction);
        await using var verification = database.CreateContext();
        Assert.Equal(
            before,
            await SnapshotAsync(verification, cancellationToken: TestContext.Current.CancellationToken));

        Assert.Equal(
            registryBefore,
            await RegistryStateAsync(verification, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>Verifies valid wide and deep forests without recursive traversal or entity materialization.</summary>
    /// <param name="deep">Whether the forest is a chain instead of one wide sibling group.</param>
    /// <returns>A task that completes after checking the validation result.</returns>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ValidateAsync_Validation_HandlesWideAndDeepForests(
        bool deep
    )
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var setup = database.CreateContext();
        await EnterpriseForestTestSupport.SeedForestAsync(
            setup,
            EnterpriseForestTestSupport.CreateForest(2049, deep),
            cancellationToken: TestContext.Current.CancellationToken,
            corrupt: false);

        var probe = new EnterpriseProbe();
        await using var context = database.CreateContext((IInterceptor)probe);
        var tree = context
            .NestedSet<TreeNode>()
            .ForScope(1);

        // Act
        var errors = (await tree
            .InTree(Guid.Empty)
            .ValidateAsync(NestedSetValidationLevel.Full, CancellationToken.None)).Issues;

        // Assert
        Assert.Empty(errors);
        Assert.Equal(0, probe.MaterializedNodes);
        Assert.Equal(0, probe.NodeUpdates);
        Assert.DoesNotContain(
            probe.Commands,
            command => command.Contains("Payload", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Verifies the shared observer counts real entities while isolating another context's counters.</summary>
    /// <returns>A task that completes after checking the materialization observer's positive control.</returns>
    [Fact]
    public async Task ToListAsync_SeparateContexts_CountMaterializationOnlyForTheirOwner()
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var setup = database.CreateContext();
        await EnterpriseForestTestSupport.SeedForestAsync(
            setup,
            EnterpriseForestTestSupport.CreateForest(3),
            cancellationToken: TestContext.Current.CancellationToken,
            corrupt: false);

        var firstProbe = new EnterpriseProbe();
        var secondProbe = new EnterpriseProbe();
        await using var first = database.CreateContext((IInterceptor)firstProbe);
        await using var second = database.CreateContext((IInterceptor)secondProbe);

        // Act
        var materialized = await first
            .Set<TreeNode>()
            .AsNoTracking()
            .ToListAsync(CancellationToken.None);

        var projectedCount = await second
            .Set<TreeNode>()
            .CountAsync(CancellationToken.None);

        // Assert
        Assert.Equal(3, materialized.Count);
        Assert.Equal(3, projectedCount);
        Assert.Equal(3, firstProbe.MaterializedNodes);
        Assert.Equal(0, secondProbe.MaterializedNodes);
    }

    /// <summary>Dispatches exactly one structural operation for projection observation.</summary>
    private static async Task ApplyStructuralOperationAsync(
        ScopedNestedSet<TreeNode, int> tree,
        string operation,
        CancellationToken cancellationToken
    )
    {
        switch (operation)
        {
            case "Move":
                await tree.MoveToAsync(3, 2, cancellationToken);
                break;
            case "Validate":
                await tree
                    .InTree(Guid.Empty)
                    .ValidateAsync(NestedSetValidationLevel.Full, cancellationToken);

                break;
            case "Rebuild":
                await tree
                    .InTree(Guid.Empty)
                    .RebuildAsync(cancellationToken);

                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }

    /// <summary>Reads the selected tree's persisted registry revision and lifecycle by mapped identity.</summary>
    private static Task<RegistryState> RegistryStateAsync(
        TreeContext context,
        CancellationToken cancellationToken
    )
    {
        var hierarchy = context.Model.FindEntityType(typeof(TreeNode))!;
        var registry = NestedSetTreeRegistryMapping.For(hierarchy)
            .Registry;

        return context
            .Set<NestedSetTreeRegistry>(registry.Name)
            .Where(row => EF.Property<int>(row, NestedSetTreeRegistryMetadata.Scope) == 1
                && EF.Property<Guid>(row, NestedSetTreeRegistryMetadata.TreeId) == Guid.Empty)
            .Select(row => new RegistryState(
                EF.Property<long>(row, NestedSetTreeRegistryMetadata.Revision),
                EF.Property<byte>(row, NestedSetTreeRegistryMetadata.Lifecycle)))
            .SingleAsync(cancellationToken);
    }

    // WHY: Tests compare these values by record equality, so every member is compared state even where
    // no test reads it by name.
    // ReSharper disable NotAccessedPositionalProperty.Local
    /// <summary>Stores the complete mutable registry state for equality and rollback assertions.</summary>
    private sealed record RegistryState(
        long Revision,
        byte Lifecycle
    );

    // ReSharper restore NotAccessedPositionalProperty.Local
}

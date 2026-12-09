namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class AutomaticMoveBudgetTests
{
    /// <summary>
    ///     A missing source or anchor is rejected during resolution, before any lock, native ranking, or write.
    /// </summary>
    /// <param name="scenario">The missing, corrupted, or cyclic source and anchor arrangement.</param>
    /// <param name="expected">The expected rejection code.</param>
    [Theory]
    [InlineData("missing-source", NestedSetErrorCode.NodeNotFound)]
    [InlineData("missing-anchor", NestedSetErrorCode.NodeNotFound)]
    public async Task MoveToAsync_AutomaticPlacementWithMissingNode_IsRejectedBeforeLocking(
        string scenario,
        NestedSetErrorCode expected
    )
    {
        // Arrange
        await using var setup = await _fixture.ResetAsync(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken,
            mode: "Strict");

        var before = await ArrangeGuardScenarioAsync(
            setup,
            scenario,
            cancellationToken: TestContext.Current.CancellationToken);

        var probe = new EnterpriseProbe();
        await using var context = await _fixture.CreateContextAsync(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken,
            mode: "Strict",
            interceptors: [probe]);

        var tree = context
            .NestedSet<OrderingNode>()
            .ForScope(1);

        var (source, target) = GuardEndpoints(scenario);

        // Act
        var error = await Record.ExceptionAsync(() => tree.MoveToAsync(source, target, CancellationToken.None));

        // Assert
        Assert.Equal(
            expected,
            Assert.IsType<NestedSetException>(error)
                .Code);

        Assert.Single(FacadeIdentityReads(probe, "Strict", context));

        // WHY: An absent public anchor cannot identify a tree to lock; resolution rejects it before mutation.
        Assert.DoesNotContain(probe.Commands, sql => NestedSetTestInfrastructure.ReferencesRegistry(context, sql));
        await AssertRejectedWithoutRankingOrWritesAsync(
            setup,
            context,
            probe,
            before,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    ///     Locked source and anchor validation rejects corrupted or cyclic moves before native ranking or writes.
    /// </summary>
    /// <param name="scenario">The missing, corrupted, or cyclic source and anchor arrangement.</param>
    /// <param name="expected">The expected rejection code.</param>
    [Theory]
    [InlineData("source-bounds", NestedSetErrorCode.InvalidStructure)]
    [InlineData("anchor-bounds", NestedSetErrorCode.InvalidStructure)]
    [InlineData("self", NestedSetErrorCode.CycleDetected)]
    [InlineData("descendant", NestedSetErrorCode.CycleDetected)]
    public async Task MoveToAsync_AutomaticPlacementWithInvalidStructure_IsRejectedUnderLock(
        string scenario,
        NestedSetErrorCode expected
    )
    {
        // Arrange
        await using var setup = await _fixture.ResetAsync(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken,
            mode: "Strict");

        var before = await ArrangeGuardScenarioAsync(
            setup,
            scenario,
            cancellationToken: TestContext.Current.CancellationToken);

        var probe = new EnterpriseProbe();
        await using var context = await _fixture.CreateContextAsync(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken,
            mode: "Strict",
            interceptors: [probe]);

        var tree = context
            .NestedSet<OrderingNode>()
            .ForScope(1);

        var (source, target) = GuardEndpoints(scenario);

        // Act
        var error = await Record.ExceptionAsync(() => tree.MoveToAsync(source, target, CancellationToken.None));

        // Assert
        Assert.Equal(
            expected,
            Assert.IsType<NestedSetException>(error)
                .Code);

        Assert.Single(FacadeIdentityReads(probe, "Strict", context));
        Assert.Contains(probe.Commands, sql => NestedSetTestInfrastructure.ReferencesRegistry(context, sql));
        await AssertRejectedWithoutRankingOrWritesAsync(
            setup,
            context,
            probe,
            before,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Seeds the guarded tree, corrupts one bound when requested, and captures its rows.</summary>
    /// <param name="setup">The context of the reset strict fixture.</param>
    /// <param name="scenario">The missing, corrupted, or cyclic source and anchor arrangement.</param>
    /// <param name="cancellationToken">The caller's token for setup work.</param>
    /// <returns>The persisted rows before the move.</returns>
    private static async Task<string[]> ArrangeGuardScenarioAsync(
        OrderingContext setup,
        string scenario,
        CancellationToken cancellationToken
    )
    {
        await SeedAsync(setup, cancellationToken: cancellationToken);

        if (scenario is "source-bounds" or "anchor-bounds")
        {
            var corruptedKey = scenario == "source-bounds"
                ? 3
                : 2;

            await setup
                .Set<OrderingNode>()
                .Where(node => node.Id == corruptedKey)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(node => node.Right, node => node.Left + 2),
                    CancellationToken.None);
        }

        return await SnapshotAsync(setup, cancellationToken: cancellationToken);
    }

    /// <summary>Selects the source and anchor keys of one guard scenario.</summary>
    /// <param name="scenario">The missing, corrupted, or cyclic source and anchor arrangement.</param>
    /// <returns>The moved source key and the anchor key.</returns>
    private static (int Source, int Target) GuardEndpoints(
        string scenario
    ) => (scenario == "missing-source"
        ? 999
        : 3, scenario switch
    {
        "missing-anchor" => 999,
        "self" => 3,
        "descendant" => 4,
        _ => 2,
    });

    /// <summary>Asserts that no native ranking or hierarchy write ran and the persisted rows are unchanged.</summary>
    /// <param name="setup">The context of the strict fixture.</param>
    /// <param name="context">The context that attempted the move.</param>
    /// <param name="probe">The probe of the attempted move.</param>
    /// <param name="before">The persisted rows before the move.</param>
    /// <param name="cancellationToken">The caller's token for the read-only verification.</param>
    private static async Task AssertRejectedWithoutRankingOrWritesAsync(
        OrderingContext setup,
        OrderingContext context,
        EnterpriseProbe probe,
        string[] before,
        CancellationToken cancellationToken
    )
    {
        Assert.DoesNotContain(
            LockedHierarchyReads(probe, "Strict", context),
            sql => sql.Contains("LAG(", StringComparison.OrdinalIgnoreCase));

        Assert.DoesNotContain(probe.Commands, IsHierarchyWrite);
        Assert.Equal(before, await SnapshotAsync(setup, cancellationToken: cancellationToken));
    }
}

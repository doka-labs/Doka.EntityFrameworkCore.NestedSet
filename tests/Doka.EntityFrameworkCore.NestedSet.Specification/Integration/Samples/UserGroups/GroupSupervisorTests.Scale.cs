using App = Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Checks server fan-in and bounded frontier SQL with actual sample entities and commands.</summary>
public abstract partial class GroupSupervisorTests
{
    /// <summary>Unique selection reads bounded status rows rather than a client candidate list (U34,U72).</summary>
    /// <param name="candidates">The number of qualifying people seeded on the selected origin.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(100)]
    public async Task ResolveAsync_UniqueSelection_ReducesCandidateFanInOnServer(
        int candidates
    )
    {
        // Arrange
        var probe = new SupervisorCommandProbe();
        await using var context = await CreateAsync(
            probe,
            cancellationToken: TestContext.Current.CancellationToken,
            planProbe: null);

        var (data, request) = await ArrangeFanInAsync(
            context,
            candidates,
            cancellationToken: TestContext.Current.CancellationToken);

        probe.Enabled = true;

        // Act
        App.SupervisorResolutionBatch result;
        try
        {
            result = await App.SupervisorQueries.ResolveAsync(
                context,
                data.TenantId,
                request,
                App.SupervisorSelection.RequireUnique,
                TestContext.Current.CancellationToken);
        }
        catch (Exception)
        {
            await QueryPlanTestSupport.WriteEvidenceAsync(
                Engine + "-usergroups-failed-fanin-" + candidates,
                probe.Commands,
                cancellationToken: TestContext.Current.CancellationToken);

            throw;
        }

        // Assert
        AssertUniqueFanIn(result, probe, context, candidates);
    }

    /// <summary>
    /// All deliberately reads the requested candidates instead of pretending that broad output is constant memory
    /// (U72).
    /// </summary>
    /// <param name="candidates">The number of qualifying people seeded on the selected origin.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(100)]
    public async Task ResolveAsync_AllSelection_ReadsTheRequestedCandidateOutput(
        int candidates
    )
    {
        // Arrange
        var probe = new SupervisorCommandProbe();
        await using var context = await CreateAsync(
            probe,
            cancellationToken: TestContext.Current.CancellationToken,
            planProbe: null);

        var (data, request) = await ArrangeFanInAsync(
            context,
            candidates,
            cancellationToken: TestContext.Current.CancellationToken);

        probe.Enabled = true;

        // Act
        App.SupervisorResolutionBatch result;
        try
        {
            result = await App.SupervisorQueries.ResolveAsync(
                context,
                data.TenantId,
                request,
                App.SupervisorSelection.All,
                TestContext.Current.CancellationToken);
        }
        catch (Exception)
        {
            await QueryPlanTestSupport.WriteEvidenceAsync(
                Engine + "-usergroups-failed-fanin-" + candidates,
                probe.Commands,
                cancellationToken: TestContext.Current.CancellationToken);

            throw;
        }

        // Assert
        AssertAllFanIn(result, probe, context, candidates);
    }

    /// <summary>The deliberately large fan-in case remains an explicit capacity profile (U63,U72).</summary>
    [Fact]
    [Trait("Category", "Capacity")]
    public async Task ResolveAsync_TenThousandCandidates_ReadOnlyAmbiguousStatus()
    {
        // Arrange
        var probe = new SupervisorCommandProbe();
        await using var context = await CreateAsync(
            probe,
            cancellationToken: TestContext.Current.CancellationToken,
            planProbe: null);

        var (data, request) = await ArrangeFanInAsync(
            context,
            10_000,
            cancellationToken: TestContext.Current.CancellationToken);

        probe.Enabled = true;

        // Act
        App.SupervisorResolutionBatch result;
        try
        {
            result = await App.SupervisorQueries.ResolveAsync(
                context,
                data.TenantId,
                request,
                App.SupervisorSelection.RequireUnique,
                TestContext.Current.CancellationToken);
        }
        catch (Exception)
        {
            await QueryPlanTestSupport.WriteEvidenceAsync(
                Engine + "-usergroups-failed-fanin-" + 10_000,
                probe.Commands,
                cancellationToken: TestContext.Current.CancellationToken);

            throw;
        }

        // Assert
        AssertUniqueFanIn(result, probe, context, 10_000);
    }

    /// <summary>
    /// The deferred four-match build allocates within its explicit consumer budget and never executes I/O (U63).
    /// </summary>
    [Fact]
    public async Task ResolutionRows_FourMatchQueryConstruction_HasNoIoOrEntityMaterialization()
    {
        // Arrange
        var probe = new SupervisorCommandProbe();
        await using var context = await CreateAsync(
            probe,
            cancellationToken: TestContext.Current.CancellationToken,
            planProbe: null);

        var data = await App.SupervisorScenarioData.CreateAsync(context, Guid.NewGuid(), CancellationToken.None);
        var match = new App.MetadataMatch(
            App.MetadataOwner.SourceUser,
            "Route",
            App.MetadataOwner.CandidateMembership,
            "Route");

        var request = data.Request() with { Matches = [match, match, match, match] };
        probe.Enabled = true;

        // Act
        var query = App.SupervisorQueries.Candidates(context, data.TenantId, request);

        // Assert
        Assert.NotNull(query.Expression);
        Assert.Empty(probe.Commands);
        Assert.Equal(0, probe.Entities);
        Assert.Empty(context.ChangeTracker.Entries());
    }
}

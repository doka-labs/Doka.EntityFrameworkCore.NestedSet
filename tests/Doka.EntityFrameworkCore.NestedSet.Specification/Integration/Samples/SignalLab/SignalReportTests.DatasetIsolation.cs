using Doka.EntityFrameworkCore.NestedSet.Samples.SignalLab;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SignalReportTests
{
    /// <summary>
    /// Repeated scenario seeds own every isolation scope and remain readable beside another explicit tenant.
    /// </summary>
    [Fact]
    public async Task CreateAsync_RepeatedScenarioSeeds_KeepTheirIsolationTenantsIndependent()
    {
        // Arrange
        // WHY: An explicitly owned database makes the four-scope/six-tree oracle independent of
        // earlier scenarios and concurrently executing suites, without disposing the shared fixture.
        await using var owned = new ModelCompatibilityDatabase();
        var probe = new SignalReportProbe();
        await using var context = await CreateContextAsync<SignalLabContext>(
            owned,
            static options => new SignalLabContext(options),
            probe,
            cancellationToken: TestContext.Current.CancellationToken);

        var firstTenant = Guid.NewGuid();
        var secondTenant = Guid.NewGuid();

        // Act
        var first = await SignalReportDataset.CreateAsync(
            context,
            5,
            false,
            firstTenant,
            TestContext.Current.CancellationToken);

        var second = await SignalReportDataset.CreateAsync(
            context,
            5,
            false,
            secondTenant,
            TestContext.Current.CancellationToken);

        var firstReport = await SignalReportBuilder.ReadAsync(context, SingleAnchor(first), CancellationToken.None);
        var secondReport = await SignalReportBuilder.ReadAsync(context, SingleAnchor(second), CancellationToken.None);
        var tenants = await context
            .Nodes
            .Select(node => node.TenantId)
            .Distinct()
            .ToArrayAsync(CancellationToken.None);

        var treeCount = await context
            .Nodes
            .Select(node => new
            {
                node.TenantId,
                TreeId = EF.Property<Guid>(node, SignalStorage.TreeId),
            })
            .Distinct()
            .CountAsync(CancellationToken.None);

        // Assert
        Assert.Equal(
            70,
            Assert.Single(firstReport)
                .Value);

        Assert.Equal(
            70,
            Assert.Single(secondReport)
                .Value);

        Assert.Equal(4, tenants.Length);
        Assert.Contains(firstTenant, tenants);
        Assert.Contains(secondTenant, tenants);
        Assert.Equal(6, treeCount);
        Assert.Empty(context.ChangeTracker.Entries());
    }
}

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public sealed partial class CompositionAncestorIndexTests
{
    /// <summary>Application getter failures remain deferred and are not swallowed by source analysis.</summary>
    [Fact]
    public async Task ToQueryString_CapturedFactGetter_RemainsUnevaluatedUntilTerminalTranslation()
    {
        // Arrange
        var options = ModelCompatibilityDatabase.Options<IndexCompositionContext>(
            "MySql",
            "Server=127.0.0.1;Database=throwing_facts;User ID=unused;Pooling=false");

        await using var provider = SelectionServices(options);
        await using var context = new IndexCompositionContext(
            new DbContextOptionsBuilder<IndexCompositionContext>(options).UseInternalServiceProvider(provider)
                .Options);

        context.ThrowFactGetter = true;
        var hierarchy = context
            .NestedSet<CompositionNode>()
            .ForScope(Guid.Empty)
            .InTree(Guid.Empty);

        var query = hierarchy.SelectAncestorsOrSelf(

            // WHY: The query expression is translated in this test before the captured context is disposed.
            // ReSharper disable once AccessToDisposedClosure
            node => context.Facts.Any(fact => fact.NodeId == node.Id),
            (node, owner, distance) => owner.Id);

        var callsAfterConstruction = context.FactGetterCalls;

        // Act
        var failure = Record.Exception(query.ToQueryString);

        // Assert
        Assert.Equal(0, callsAfterConstruction);
        Assert.IsType<InvalidOperationException>(failure);
        Assert.Contains("Test fact getter must remain deferred", failure.ToString(), StringComparison.Ordinal);
        Assert.True(context.FactGetterCalls > 0);
    }

    /// <summary>The EF multiple-context guard still rejects a fact source from a different context.</summary>
    [Fact]
    public async Task ToQueryString_CapturedForeignContextFacts_RemainRejectedAtTerminalTranslation()
    {
        // Arrange
        var options = ModelCompatibilityDatabase.Options<IndexCompositionContext>(
            "MySql",
            "Server=127.0.0.1;Database=foreign_facts;User ID=unused;Pooling=false");

        await using var provider = SelectionServices(options);
        var ownedOptions = new DbContextOptionsBuilder<IndexCompositionContext>(options)
            .UseInternalServiceProvider(provider)
            .Options;

        await using var context = new IndexCompositionContext(ownedOptions);
        await using var foreign = new IndexCompositionContext(ownedOptions);
        IQueryable<SelectionFact> facts = context.Set<SelectionFact>();
        var query = context
            .NestedSet<CompositionNode>()
            .ForScope(Guid.Empty)
            .InTree(Guid.Empty)
            .SelectAncestorsOrSelf(

                // WHY: The test reassigns the captured fact source so each translation must read the live closure
                // value.
                // ReSharper disable once AccessToModifiedClosure
                node => facts.Any(fact => fact.NodeId == node.Id),
                (node, owner, distance) => owner.Id);

        // Act
        var owned = query.ToQueryString();
        facts = foreign.Set<SelectionFact>();
        var failure = Record.Exception(query.ToQueryString);

        // Assert
        Assert.NotEmpty(owned);
        Assert.IsType<InvalidOperationException>(failure);
        Assert.Contains("multiple context instances", failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Empty(foreign.ChangeTracker.Entries());
    }
}

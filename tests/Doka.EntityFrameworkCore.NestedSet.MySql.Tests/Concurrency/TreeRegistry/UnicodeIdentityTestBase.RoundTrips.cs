namespace Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

public abstract partial class UnicodeIdentityTestBase
{
    /// <summary>
    /// Native character bounds accept a supplementary text identity without conflating neighboring identities.
    /// </summary>
    /// <param name="role">The independent identity role receiving the supplementary value.</param>
    [Theory]
    [InlineData("Scope")]
    [InlineData("TreeId")]
    public async Task InsertRootAsync_SupplementaryTextIdentity_RoundTripsWithoutAliasing(
        string role
    )
    {
        // Arrange
        await using var context = await _fixture.CreateContextAsync<UnicodeTextIdentityContext>(
            Engine,
            static options => new UnicodeTextIdentityContext(options),
            cancellationToken: TestContext.Current.CancellationToken);

        var identities = ArrangeRoundTripIdentities(false, static value => value, role);
        var root = new UnicodeIdentityNode<string> { Id = identities.FirstId };
        var child = new UnicodeIdentityNode<string> { Id = identities.FirstId + 1 };
        var other = new UnicodeIdentityNode<string> { Id = identities.FirstId + 2 };
        var hierarchy = context.NestedSet<UnicodeIdentityNode<string>>();

        // Act
        await hierarchy
            .ForScope(identities.Scope)
            .InsertRootAsync(root, identities.TreeId, TestContext.Current.CancellationToken);

        await hierarchy
            .ForScope(identities.Scope)
            .InsertChildAsync(child, root.Id, TestContext.Current.CancellationToken);

        await hierarchy
            .ForScope(identities.OtherScope)
            .InsertRootAsync(other, identities.OtherTreeId, TestContext.Current.CancellationToken);

        // WHY: A facade is allowed to detach completed inserts. Loading the exact root proves that this save
        // contains a tracked ordering change and therefore constructs its own complete Unicode lock request.
        var trackedRoot = await context
            .Set<UnicodeIdentityNode<string>>()
            .SingleAsync(node => node.Id == root.Id, TestContext.Current.CancellationToken);

        trackedRoot.Name = "Updated";
        await context.SaveNestedSetChangesAsync(
            true,
            token => context.SaveChangesAsync(false, token),
            TestContext.Current.CancellationToken);

        // Assert
        await AssertRoundTripAsync(context, identities, role, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Native character bounds accept a supplementary converted identity without conflating neighboring identities.
    /// </summary>
    /// <param name="role">The independent identity role receiving the supplementary value.</param>
    [Theory]
    [InlineData("Scope")]
    [InlineData("TreeId")]
    public async Task InsertRootAsync_SupplementaryConvertedIdentity_RoundTripsWithoutAliasing(
        string role
    )
    {
        // Arrange
        await using var context = await _fixture.CreateContextAsync<UnicodeConvertedIdentityContext>(
            Engine,
            static options => new UnicodeConvertedIdentityContext(options),
            cancellationToken: TestContext.Current.CancellationToken);

        var identities = ArrangeRoundTripIdentities(false, static value => new UnicodeIdentityValue(value), role);
        var root = new UnicodeIdentityNode<UnicodeIdentityValue> { Id = identities.FirstId };
        var child = new UnicodeIdentityNode<UnicodeIdentityValue> { Id = identities.FirstId + 1 };
        var other = new UnicodeIdentityNode<UnicodeIdentityValue> { Id = identities.FirstId + 2 };
        var hierarchy = context.NestedSet<UnicodeIdentityNode<UnicodeIdentityValue>>();

        // Act
        await hierarchy
            .ForScope(identities.Scope)
            .InsertRootAsync(root, identities.TreeId, TestContext.Current.CancellationToken);

        await hierarchy
            .ForScope(identities.Scope)
            .InsertChildAsync(child, root.Id, TestContext.Current.CancellationToken);

        await hierarchy
            .ForScope(identities.OtherScope)
            .InsertRootAsync(other, identities.OtherTreeId, TestContext.Current.CancellationToken);

        // WHY: A facade is allowed to detach completed inserts. Loading the exact root proves that this save
        // contains a tracked ordering change and therefore constructs its own complete Unicode lock request.
        var trackedRoot = await context
            .Set<UnicodeIdentityNode<UnicodeIdentityValue>>()
            .SingleAsync(node => node.Id == root.Id, TestContext.Current.CancellationToken);

        trackedRoot.Name = "Updated";
        await context.SaveNestedSetChangesAsync(
            true,
            token => context.SaveChangesAsync(false, token),
            TestContext.Current.CancellationToken);

        // Assert
        await AssertRoundTripAsync(context, identities, role, cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// A byte-backed converter accepts its full supplementary bound without conflating neighboring identities.
    /// </summary>
    /// <param name="role">The independent identity role receiving the supplementary value.</param>
    [Theory]
    [InlineData("Scope")]
    [InlineData("TreeId")]
    public async Task InsertRootAsync_SupplementaryBinaryIdentity_RoundTripsWithoutAliasing(
        string role
    )
    {
        // Arrange
        await using var context = await _fixture.CreateContextAsync<UnicodeBinaryIdentityContext>(
            Engine,
            static options => new UnicodeBinaryIdentityContext(options),
            cancellationToken: TestContext.Current.CancellationToken);

        var identities = ArrangeRoundTripIdentities(true, static value => value, role);
        var root = new UnicodeIdentityNode<string> { Id = identities.FirstId };
        var child = new UnicodeIdentityNode<string> { Id = identities.FirstId + 1 };
        var other = new UnicodeIdentityNode<string> { Id = identities.FirstId + 2 };
        var hierarchy = context.NestedSet<UnicodeIdentityNode<string>>();

        // Act
        await hierarchy
            .ForScope(identities.Scope)
            .InsertRootAsync(root, identities.TreeId, TestContext.Current.CancellationToken);

        await hierarchy
            .ForScope(identities.Scope)
            .InsertChildAsync(child, root.Id, TestContext.Current.CancellationToken);

        await hierarchy
            .ForScope(identities.OtherScope)
            .InsertRootAsync(other, identities.OtherTreeId, TestContext.Current.CancellationToken);

        // WHY: A facade is allowed to detach completed inserts. Loading the exact root proves that this save
        // contains a tracked ordering change and therefore constructs its own complete Unicode lock request.
        var trackedRoot = await context
            .Set<UnicodeIdentityNode<string>>()
            .SingleAsync(node => node.Id == root.Id, TestContext.Current.CancellationToken);

        trackedRoot.Name = "Updated";
        await context.SaveNestedSetChangesAsync(
            true,
            token => context.SaveChangesAsync(false, token),
            TestContext.Current.CancellationToken);

        // Assert
        await AssertRoundTripAsync(context, identities, role, cancellationToken: TestContext.Current.CancellationToken);
    }
}

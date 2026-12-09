namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Verifies assigned default scalar keys remain present parents rather than root sentinels.</summary>
public abstract partial class TypedParentContractTests : ProviderTest
{
    private static readonly Guid s_source = Guid.Parse("41000000-0000-0000-0000-000000000001");
    private static readonly Guid s_target = Guid.Parse("41000000-0000-0000-0000-000000000002");
    private static readonly Guid s_child = Guid.Parse("42000000-0000-0000-0000-000000000001");
    private static readonly Guid s_other = Guid.Parse("42000000-0000-0000-0000-000000000002");
    private readonly ModelCompatibilityDatabase _convertedFixture;
    private readonly RelationalFixture _fixture;

    /// <summary>Creates assigned-key contracts on the existing relational fixture.</summary>
    /// <param name="fixture">The owner of the reusable provider databases.</param>
    /// <param name="convertedFixture">The existing database owner for the private converted-key model.</param>
    protected TypedParentContractTests(
        IProviderFixture<RelationalFixture> fixture,
        IProviderFixture<ModelCompatibilityDatabase> convertedFixture
    ) : base(fixture)
    {
        _fixture = fixture.Value;
        _convertedFixture = convertedFixture.Value;
    }

    /// <summary>Insertion and parent queries keep a present parent keyed zero.</summary>
    /// <returns>A task that completes after verifying root absence and child parent presence separately.</returns>
    [Fact]
    public async Task InsertChildAsync_IntegerDefaultKeyParent_PreservesParentPresence()
    {
        // Arrange
        await using var context = await CreateContextAsync<ConstrainedNode>(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken);

        var hierarchy = await ArrangeDefaultKeyRootAsync<ConstrainedNode, int>(
            context,
            IntegerNode,
            s_source,
            cancellationToken: TestContext.Current.CancellationToken);

        var child = IntegerNode(1);

        // Act
        await hierarchy.InsertChildAsync(child, 0, TestContext.Current.CancellationToken);

        // Assert
        await AssertInsertedBelowDefaultKeyAsync(
            hierarchy,
            child,
            1,
            static node => node.ParentId,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>A move below a root keyed zero keeps a present parent and tree.</summary>
    /// <returns>A task that completes after verifying both source and destination remain valid.</returns>
    [Fact]
    public async Task MoveToAsync_IntegerDefaultKeyParent_PreservesParentPresence()
    {
        // Arrange
        await using var context = await CreateContextAsync<ConstrainedNode>(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken);

        var hierarchy = await ArrangeDefaultKeyRootAsync<ConstrainedNode, int>(
            context,
            IntegerNode,
            s_target,
            cancellationToken: TestContext.Current.CancellationToken);

        await hierarchy.InsertRootAsync(IntegerNode(2), s_source, TestContext.Current.CancellationToken);
        await hierarchy.InsertChildAsync(IntegerNode(1), 2, TestContext.Current.CancellationToken);

        // Act
        await hierarchy.MoveToAsync(1, 0, TestContext.Current.CancellationToken);

        // Assert
        await AssertReparentedToDefaultKeyAsync(
            hierarchy,
            1,
            2,
            static node => node.ParentId,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Detaching below a root keyed zero creates a genuinely absent parent.</summary>
    /// <returns>A task that completes after verifying the original and detached roots have no parent.</returns>
    [Fact]
    public async Task DetachAsTreeAsync_IntegerDefaultKeyParent_CreatesAbsentParent()
    {
        // Arrange
        await using var context = await CreateContextAsync<ConstrainedNode>(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken);

        var hierarchy = await ArrangeDefaultKeyRootAsync<ConstrainedNode, int>(
            context,
            IntegerNode,
            s_source,
            cancellationToken: TestContext.Current.CancellationToken);

        await hierarchy.InsertChildAsync(IntegerNode(1), 0, TestContext.Current.CancellationToken);
        await hierarchy.InsertChildAsync(IntegerNode(2), 1, TestContext.Current.CancellationToken);

        // Act
        await hierarchy.DetachAsTreeAsync(1, s_target, TestContext.Current.CancellationToken);

        // Assert
        await AssertDetachedFromDefaultKeyAsync(
            hierarchy,
            1,
            static node => node.ParentId,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Insertion and parent queries keep a present parent keyed Guid.Empty.</summary>
    /// <returns>A task that completes after verifying root absence and child parent presence separately.</returns>
    [Fact]
    public async Task InsertChildAsync_GuidDefaultKeyParent_PreservesParentPresence()
    {
        // Arrange
        await using var context = await CreateContextAsync<GuidNode>(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken);

        var hierarchy = await ArrangeDefaultKeyRootAsync<GuidNode, Guid>(
            context,
            GuidNodeFor,
            s_source,
            cancellationToken: TestContext.Current.CancellationToken);

        var child = GuidNodeFor(s_child);

        // Act
        await hierarchy.InsertChildAsync(child, Guid.Empty, TestContext.Current.CancellationToken);

        // Assert
        await AssertInsertedBelowDefaultKeyAsync(
            hierarchy,
            child,
            s_child,
            static node => node.ParentId,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>A move below a root keyed Guid.Empty keeps a present parent and tree.</summary>
    /// <returns>A task that completes after verifying both source and destination remain valid.</returns>
    [Fact]
    public async Task MoveToAsync_GuidDefaultKeyParent_PreservesParentPresence()
    {
        // Arrange
        await using var context = await CreateContextAsync<GuidNode>(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken);

        var hierarchy = await ArrangeDefaultKeyRootAsync<GuidNode, Guid>(
            context,
            GuidNodeFor,
            s_target,
            cancellationToken: TestContext.Current.CancellationToken);

        await hierarchy.InsertRootAsync(GuidNodeFor(s_other), s_source, TestContext.Current.CancellationToken);
        await hierarchy.InsertChildAsync(GuidNodeFor(s_child), s_other, TestContext.Current.CancellationToken);

        // Act
        await hierarchy.MoveToAsync(s_child, Guid.Empty, TestContext.Current.CancellationToken);

        // Assert
        await AssertReparentedToDefaultKeyAsync(
            hierarchy,
            s_child,
            s_other,
            static node => node.ParentId,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Detaching below a root keyed Guid.Empty creates a genuinely absent parent.</summary>
    /// <returns>A task that completes after verifying the original and detached roots have no parent.</returns>
    [Fact]
    public async Task DetachAsTreeAsync_GuidDefaultKeyParent_CreatesAbsentParent()
    {
        // Arrange
        await using var context = await CreateContextAsync<GuidNode>(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken);

        var hierarchy = await ArrangeDefaultKeyRootAsync<GuidNode, Guid>(
            context,
            GuidNodeFor,
            s_source,
            cancellationToken: TestContext.Current.CancellationToken);

        await hierarchy.InsertChildAsync(GuidNodeFor(s_child), Guid.Empty, TestContext.Current.CancellationToken);
        await hierarchy.InsertChildAsync(GuidNodeFor(s_other), s_child, TestContext.Current.CancellationToken);

        // Act
        await hierarchy.DetachAsTreeAsync(s_child, s_target, TestContext.Current.CancellationToken);

        // Assert
        await AssertDetachedFromDefaultKeyAsync(
            hierarchy,
            s_child,
            static node => node.ParentId,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Insertion and parent queries keep a present parent keyed a converted default.</summary>
    /// <returns>A task that completes after verifying root absence and child parent presence separately.</returns>
    [Fact]
    public async Task InsertChildAsync_ConvertedOperatorFreeDefaultKeyParent_PreservesParentPresence()
    {
        // Arrange
        await using var context = await CreateContextAsync<OperatorFreeNode>(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken);

        var hierarchy = await ArrangeDefaultKeyRootAsync<OperatorFreeNode, OperatorFreeKey>(
            context,
            ConvertedNode,
            s_source,
            cancellationToken: TestContext.Current.CancellationToken);

        var child = ConvertedNode(new OperatorFreeKey(1));

        // Act
        await hierarchy.InsertChildAsync(child, default(OperatorFreeKey), TestContext.Current.CancellationToken);

        // Assert
        await AssertInsertedBelowDefaultKeyAsync(
            hierarchy,
            child,
            new OperatorFreeKey(1),
            static node => node.ParentId,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>A move below a root keyed a converted default keeps a present parent and tree.</summary>
    /// <returns>A task that completes after verifying both source and destination remain valid.</returns>
    [Fact]
    public async Task MoveToAsync_ConvertedOperatorFreeDefaultKeyParent_PreservesParentPresence()
    {
        // Arrange
        await using var context = await CreateContextAsync<OperatorFreeNode>(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken);

        var hierarchy = await ArrangeDefaultKeyRootAsync<OperatorFreeNode, OperatorFreeKey>(
            context,
            ConvertedNode,
            s_target,
            cancellationToken: TestContext.Current.CancellationToken);

        await hierarchy.InsertRootAsync(
            ConvertedNode(new OperatorFreeKey(2)),
            s_source,
            TestContext.Current.CancellationToken);

        await hierarchy.InsertChildAsync(
            ConvertedNode(new OperatorFreeKey(1)),
            new OperatorFreeKey(2),
            TestContext.Current.CancellationToken);

        // Act
        await hierarchy.MoveToAsync(new OperatorFreeKey(1), default, TestContext.Current.CancellationToken);

        // Assert
        await AssertReparentedToDefaultKeyAsync(
            hierarchy,
            new OperatorFreeKey(1),
            new OperatorFreeKey(2),
            static node => node.ParentId,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Detaching below a root keyed a converted default creates a genuinely absent parent.</summary>
    /// <returns>A task that completes after verifying the original and detached roots have no parent.</returns>
    [Fact]
    public async Task DetachAsTreeAsync_ConvertedOperatorFreeDefaultKeyParent_CreatesAbsentParent()
    {
        // Arrange
        await using var context = await CreateContextAsync<OperatorFreeNode>(
            Engine,
            cancellationToken: TestContext.Current.CancellationToken);

        var hierarchy = await ArrangeDefaultKeyRootAsync<OperatorFreeNode, OperatorFreeKey>(
            context,
            ConvertedNode,
            s_source,
            cancellationToken: TestContext.Current.CancellationToken);

        await hierarchy.InsertChildAsync(
            ConvertedNode(new OperatorFreeKey(1)),
            default(OperatorFreeKey),
            TestContext.Current.CancellationToken);

        await hierarchy.InsertChildAsync(
            ConvertedNode(new OperatorFreeKey(2)),
            new OperatorFreeKey(1),
            TestContext.Current.CancellationToken);

        // Act
        await hierarchy.DetachAsTreeAsync(new OperatorFreeKey(1), s_target, TestContext.Current.CancellationToken);

        // Assert
        await AssertDetachedFromDefaultKeyAsync(
            hierarchy,
            new OperatorFreeKey(1),
            static node => node.ParentId,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>Creates an assigned integer key, including zero, on the existing restrictive-FK model.</summary>
    private static ConstrainedNode IntegerNode(
        int key
    ) => new() { Id = key };

    /// <summary>Creates an assigned Guid key, including Guid.Empty, on the existing Guid model.</summary>
    private static GuidNode GuidNodeFor(
        Guid key
    ) => new() { Id = key };

    /// <summary>Creates the operator-free converted model while reusing the existing provider database owner.</summary>
    private static OperatorFreeNode ConvertedNode(
        OperatorFreeKey key
    ) => new() { Id = key };

    /// <summary>Resets only the model used by this scalar-key representation.</summary>
    /// <param name="engine">The real database engine used by the case.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    private async Task<DbContext> CreateContextAsync<TEntity>(
        string engine,
        CancellationToken cancellationToken
    )
    {
        if (typeof(TEntity) != typeof(OperatorFreeNode))
        {
            var database = await _fixture.ResetAsync(engine, cancellationToken: cancellationToken);

            return database.CreateContext();
        }

        var context = await _convertedFixture.CreateContextAsync<OperatorFreeContext>(
            engine,
            static options => new OperatorFreeContext(options),
            cancellationToken: cancellationToken);

        await context
            .Set<OperatorFreeNode>()
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(node => node.ParentId, (OperatorFreeKey?)null),
                cancellationToken);

        await context
            .Set<OperatorFreeNode>()
            .ExecuteDeleteAsync(cancellationToken);

        await context.ClearNestedSetTreeRegistriesAsync(cancellationToken);

        return context;
    }
}

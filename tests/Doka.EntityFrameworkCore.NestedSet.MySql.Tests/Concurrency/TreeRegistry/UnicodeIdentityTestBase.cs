namespace Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

/// <summary>Verifies Unicode identity bounds and transport using the fixture's actual MySQL-family engine.</summary>
public abstract partial class UnicodeIdentityTestBase : ProviderTest
{
    private static int s_nextNode = 7000000;
    private readonly ModelCompatibilityDatabase _fixture;
    private readonly ITestOutputHelper _output;

    /// <summary>Uses the existing class fixture without creating a second provider container.</summary>
    /// <param name="fixture">The immutable engine-bound compatibility database.</param>
    /// <param name="output">The native stored-value and length evidence sink.</param>
    protected UnicodeIdentityTestBase(
        IProviderFixture<ModelCompatibilityDatabase> fixture,
        ITestOutputHelper output
    ) : base(fixture)
    {
        _fixture = fixture.Value;
        _output = output;
    }

    /// <summary>The optional Scope is unnecessary for accepting the full native TreeId character bound.</summary>
    [Fact]
    public async Task InsertRootAsync_ScopelessTreeId_UsesNativeCharacterLength()
    {
        // Arrange
        await using var context = await _fixture.CreateContextAsync<UnicodeScopelessIdentityContext>(
            Engine,
            static options => new UnicodeScopelessIdentityContext(options),
            cancellationToken: TestContext.Current.CancellationToken);

        var node = new UnicodeIdentityNode<string> { Id = Interlocked.Increment(ref s_nextNode) };
        var treeId = Supplementary('s');

        // Act
        await context
            .NestedSet<UnicodeIdentityNode<string>>()
            .InsertRootAsync(node, treeId, CancellationToken.None);

        // Assert
        var stored = await context
            .NestedSet<UnicodeIdentityNode<string>>()
            .InTree(treeId)
            .Nodes
            .SingleAsync(CancellationToken.None);

        Assert.Equal(node.Id, stored.Id);
        Assert.Equal(treeId, stored.TreeId);
        Assert.Equal((1L, 2L, 0, 0L), (stored.Left, stored.Right, stored.Depth, stored.Position));
        var native = await ReadNativeAsync(
            context,
            node.Id,
            false,
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.Equal(treeId, native.TreeId);
        Assert.Equal((12, 45), (native.TreeCharacters, native.TreeBytes));
        WriteNative("scopeless", "TreeId", native);
    }

    /// <summary>A scopeless overflow is rejected before even reserving the invalid TreeId.</summary>
    [Fact]
    public async Task InsertRootAsync_ScopelessOverflow_DoesNotReserveTreeId()
    {
        // Arrange
        var probe = new UnicodeIdentityCommandProbe();
        await using var context = await _fixture.CreateContextAsync<UnicodeScopelessIdentityContext>(
            Engine,
            static options => new UnicodeScopelessIdentityContext(options),
            cancellationToken: TestContext.Current.CancellationToken,
            probe);

        var node = new UnicodeIdentityNode<string> { Id = Interlocked.Increment(ref s_nextNode) };
        var entity = context.Model.FindEntityType(typeof(UnicodeIdentityNode<string>))!;
        var before = await RegistryCountAsync(
            context,
            entity,
            cancellationToken: TestContext.Current.CancellationToken);

        probe.Reset();

        // Act
        var failure = await Record.ExceptionAsync(() => context
            .NestedSet<UnicodeIdentityNode<string>>()
            .InsertRootAsync(node, Supplementary('s') + "x", CancellationToken.None));

        // Assert
        Assert.Equal(
            "TreeId",
            Assert.IsType<ArgumentException>(failure)
                .ParamName);

        Assert.Equal(0, probe.CommandCount);
        Assert.Equal(
            EntityState.Detached,
            context.Entry(node)
                .State);

        Assert.Equal(
            before,
            await RegistryCountAsync(context, entity, cancellationToken: TestContext.Current.CancellationToken));
    }
}

namespace Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

public abstract partial class UnicodeIdentityTestBase
{
    /// <summary>
    /// Overflowing and malformed text identities fail before any payload or registry command is attempted.
    /// </summary>
    /// <param name="role">The independently rejected Scope or TreeId role.</param>
    /// <param name="invalid">The overflowing or malformed provider value.</param>
    [Theory]
    [InlineData("Scope", "overflow")]
    [InlineData("TreeId", "overflow")]
    [InlineData("Scope", "high")]
    [InlineData("TreeId", "high")]
    [InlineData("Scope", "low")]
    [InlineData("TreeId", "low")]
    public async Task InsertRootAsync_InvalidTextIdentity_IsRejectedBeforeNativeCommands(
        string role,
        string invalid
    )
    {
        // Arrange
        var probe = new UnicodeIdentityCommandProbe();
        await using var context = await _fixture.CreateContextAsync<UnicodeTextIdentityContext>(
            Engine,
            static options => new UnicodeTextIdentityContext(options),
            cancellationToken: TestContext.Current.CancellationToken,
            probe);

        var (scope, treeId) = ArrangeRejectedIdentity(static value => value, role, InvalidText(invalid));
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
            .ForScope(scope)
            .InsertRootAsync(node, treeId, TestContext.Current.CancellationToken));

        // Assert
        await AssertRejectedBeforeNativeCommandsAsync(
            context,
            entity,
            new RejectedIdentityInsert<string>(failure, role, probe, node, before),
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Overflowing and malformed converted identities fail before any payload or registry command is attempted.
    /// </summary>
    /// <param name="role">The independently rejected Scope or TreeId role.</param>
    /// <param name="invalid">The overflowing or malformed provider value.</param>
    [Theory]
    [InlineData("Scope", "overflow")]
    [InlineData("TreeId", "overflow")]
    [InlineData("Scope", "high")]
    [InlineData("TreeId", "high")]
    [InlineData("Scope", "low")]
    [InlineData("TreeId", "low")]
    public async Task InsertRootAsync_InvalidConvertedIdentity_IsRejectedBeforeNativeCommands(
        string role,
        string invalid
    )
    {
        // Arrange
        var probe = new UnicodeIdentityCommandProbe();
        await using var context = await _fixture.CreateContextAsync<UnicodeConvertedIdentityContext>(
            Engine,
            static options => new UnicodeConvertedIdentityContext(options),
            cancellationToken: TestContext.Current.CancellationToken,
            probe);

        var (scope, treeId) = ArrangeRejectedIdentity(
            static value => new UnicodeIdentityValue(value),
            role,
            InvalidText(invalid));

        var node = new UnicodeIdentityNode<UnicodeIdentityValue> { Id = Interlocked.Increment(ref s_nextNode) };
        var entity = context.Model.FindEntityType(typeof(UnicodeIdentityNode<UnicodeIdentityValue>))!;
        var before = await RegistryCountAsync(
            context,
            entity,
            cancellationToken: TestContext.Current.CancellationToken);

        probe.Reset();

        // Act
        var failure = await Record.ExceptionAsync(() => context
            .NestedSet<UnicodeIdentityNode<UnicodeIdentityValue>>()
            .ForScope(scope)
            .InsertRootAsync(node, treeId, TestContext.Current.CancellationToken));

        // Assert
        await AssertRejectedBeforeNativeCommandsAsync(
            context,
            entity,
            new RejectedIdentityInsert<UnicodeIdentityValue>(failure, role, probe, node, before),
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// A byte-backed converter retains its actual byte bound rather than accepting character overflow.
    /// </summary>
    /// <param name="role">The independently rejected binary identity role.</param>
    [Theory]
    [InlineData("Scope")]
    [InlineData("TreeId")]
    public async Task InsertRootAsync_ConvertedBinaryOverflow_IsRejectedBeforeNativeCommands(
        string role
    )
    {
        // Arrange
        var probe = new UnicodeIdentityCommandProbe();
        await using var context = await _fixture.CreateContextAsync<UnicodeBinaryIdentityContext>(
            Engine,
            static options => new UnicodeBinaryIdentityContext(options),
            cancellationToken: TestContext.Current.CancellationToken,
            probe);

        var (scope, treeId) = ArrangeRejectedIdentity(
            static value => value,
            role,
            "a" + string.Concat(Enumerable.Repeat("\U0001F600", 12)));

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
            .ForScope(scope)
            .InsertRootAsync(node, treeId, TestContext.Current.CancellationToken));

        // Assert
        await AssertRejectedBeforeNativeCommandsAsync(
            context,
            entity,
            new RejectedIdentityInsert<string>(failure, role, probe, node, before),
            cancellationToken: TestContext.Current.CancellationToken);
    }
}

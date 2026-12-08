namespace Doka.EntityFrameworkCore.NestedSet.Tests.PostgreSql;

/// <summary>Executes PostgreSQL-only Unicode identity aliases with the actual provider-generated C# model.</summary>
public sealed class UnicodeIdentityAliasCompiledModelTests : ProviderTest,
    IClassFixture<ProviderFixture<MigrationFixture, PostgreSqlEngine>>
{
    private readonly MigrationFixture _fixture;

    /// <summary>Uses the PostgreSQL-owned migration fixture.</summary>
    /// <param name="fixture">The fixture bound to this suite.</param>
    public UnicodeIdentityAliasCompiledModelTests(
        ProviderFixture<MigrationFixture, PostgreSqlEngine> fixture
    ) : base(fixture)
    {
        _fixture = fixture.Value;
    }

    /// <summary>Retains PostgreSQL's explicit bounded alias instead of requiring a canonical type spelling.</summary>
    /// <param name="scopeRole">Whether Scope carries the overflowing value.</param>
    /// <param name="overflow">Whether the native character count exceeds the declared bound.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task InsertRootAsync_GeneratedBoundedAlias_PreservesCharacterContract(
        bool scopeRole,
        bool overflow
    )
    {
        // Arrange
        await using var database = await _fixture.CreateDatabaseAsync(
            "PostgreSql",
            qualifySchema: false,
            cancellationToken: TestContext.Current.CancellationToken,
            configureOptions: null,
            configureDesignServices: null);

        await using var source = database.CreateContext();
        var options = new DbContextOptionsBuilder<UnicodeIdentityAliasCompiledContext>().UseNpgsql(
            source.Database.GetConnectionString()!,
            provider => provider
                .CommandTimeout(0)
                .UseNestedSets());

        await using var design = new UnicodeIdentityAliasCompiledContext(options.Options);
        var model = CompiledModelTestSupport.Generate(design);
        await using var context = new UnicodeIdentityAliasCompiledContext(
            options.UseModel(model)
                .Options);

        await context.Database.EnsureCreatedAsync(CancellationToken.None);
        var suffix = string.Concat(Enumerable.Repeat("\U0001f600", 7));
        var scope = "s"
            + suffix
            + (overflow && scopeRole
                ? "x"
                : string.Empty);

        var tree = "t"
            + suffix
            + (overflow && !scopeRole
                ? "x"
                : string.Empty);

        // Act
        var error = await Record.ExceptionAsync(() => context
            .NestedSet<UnicodeIdentityCompiledNode>()
            .ForScope(scope)
            .InsertRootAsync(new UnicodeIdentityCompiledNode { Id = 1 }, tree, CancellationToken.None));

        // Assert
        Assert.Same(model, context.Model);
        var entity = context.Model.FindEntityType(typeof(UnicodeIdentityCompiledNode))!;
        Assert.Equal(
            "bpchar",
            entity.FindProperty(nameof(UnicodeIdentityCompiledNode.Scope))!.GetRelationalTypeMapping()
                .StoreTypeNameBase);

        Assert.Equal(
            "bpchar",
            entity.FindProperty(nameof(UnicodeIdentityCompiledNode.TreeId))!.GetRelationalTypeMapping()
                .StoreTypeNameBase);

        if (overflow)
        {
            Assert.Equal(
                scopeRole
                    ? "Scope"
                    : "TreeId",
                Assert.IsType<ArgumentException>(error)
                    .ParamName);

            Assert.Empty(
                await context
                    .Set<UnicodeIdentityCompiledNode>()
                    .ToArrayAsync(CancellationToken.None));
        }
        else
        {
            Assert.Null(error);
            var stored = await context
                .Set<UnicodeIdentityCompiledNode>()
                .SingleAsync(CancellationToken.None);

            Assert.Equal(scope, stored.Scope);
            Assert.Equal(tree, stored.TreeId);
        }
    }
}

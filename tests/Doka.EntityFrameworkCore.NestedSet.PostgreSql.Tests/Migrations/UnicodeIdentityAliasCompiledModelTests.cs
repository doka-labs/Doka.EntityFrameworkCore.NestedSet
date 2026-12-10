using Microsoft.EntityFrameworkCore.Metadata;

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

    /// <summary>Retains PostgreSQL's explicit bounded alias and stores identities at its character bound.</summary>
    /// <param name="scopeRole">Whether Scope rather than TreeId carries the boundary value.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InsertRootAsync_GeneratedBoundedAliasAtBoundary_StoresBothIdentities(
        bool scopeRole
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
        var (options, model) = await ArrangeCompiledModelAsync(source);
        await using var context = new UnicodeIdentityAliasCompiledContext(
            options.UseModel(model)
                .Options);

        await context.Database.EnsureCreatedAsync(CancellationToken.None);
        var (scope, tree) = AliasIdentities(scopeRole, overflow: false);

        // Act
        await context
            .NestedSet<UnicodeIdentityCompiledNode>()
            .ForScope(scope)
            .InsertRootAsync(new UnicodeIdentityCompiledNode { Id = 1 }, tree, CancellationToken.None);

        // Assert
        AssertGeneratedBpcharModel(context, model);
        var stored = await context
            .Set<UnicodeIdentityCompiledNode>()
            .SingleAsync(CancellationToken.None);

        Assert.Equal(scope, stored.Scope);
        Assert.Equal(tree, stored.TreeId);
    }

    /// <summary>Rejects an identity beyond PostgreSQL's explicit bounded alias before any row is stored.</summary>
    /// <param name="scopeRole">Whether Scope rather than TreeId carries the boundary value.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InsertRootAsync_GeneratedBoundedAliasBeyondBoundary_IsRejected(
        bool scopeRole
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
        var (options, model) = await ArrangeCompiledModelAsync(source);
        await using var context = new UnicodeIdentityAliasCompiledContext(
            options.UseModel(model)
                .Options);

        await context.Database.EnsureCreatedAsync(CancellationToken.None);
        var (scope, tree) = AliasIdentities(scopeRole, overflow: true);

        // Act
        var error = await Record.ExceptionAsync(() => context
            .NestedSet<UnicodeIdentityCompiledNode>()
            .ForScope(scope)
            .InsertRootAsync(new UnicodeIdentityCompiledNode { Id = 1 }, tree, CancellationToken.None));

        // Assert
        AssertGeneratedBpcharModel(context, model);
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

    /// <summary>Generates the provider's compiled model for the alias context on the fixture database.</summary>
    /// <param name="source">A context whose connection string selects the isolated database.</param>
    /// <returns>The provider options and the generated compiled model.</returns>
    private static async Task<(DbContextOptionsBuilder<UnicodeIdentityAliasCompiledContext> Options, IModel Model)>
        ArrangeCompiledModelAsync(
            DbContext source
        )
    {
        var options = new DbContextOptionsBuilder<UnicodeIdentityAliasCompiledContext>().UseNpgsql(
            source.Database.GetConnectionString()!,
            provider => provider
                .SetPostgresVersion(DatabaseTestTargets.PostgreSql)
                .CommandTimeout(0)
                .UseNestedSets());

        await using var design = new UnicodeIdentityAliasCompiledContext(options.Options);

        return (options, CompiledModelTestSupport.Generate(design));
    }

    /// <summary>Creates Scope and TreeId values at, or one scalar beyond, the bounded alias length.</summary>
    /// <param name="scopeRole">Whether Scope rather than TreeId carries the boundary value.</param>
    /// <param name="overflow">Whether the boundary value exceeds the declared bound by one scalar.</param>
    /// <returns>The Scope and TreeId of the inserted root.</returns>
    private static (string Scope, string Tree) AliasIdentities(
        bool scopeRole,
        bool overflow
    )
    {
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

        return (scope, tree);
    }

    /// <summary>Asserts that the context uses the generated model with bpchar mappings for both roles.</summary>
    /// <param name="context">The context of the generated model.</param>
    /// <param name="model">The generated compiled model.</param>
    private static void AssertGeneratedBpcharModel(
        UnicodeIdentityAliasCompiledContext context,

        // WHY: This Assert helper reads the parameter only inside assertions, which is its whole purpose.
        // ReSharper disable once ParameterOnlyUsedForPreconditionCheck.Local
        IModel model
    )
    {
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
    }
}

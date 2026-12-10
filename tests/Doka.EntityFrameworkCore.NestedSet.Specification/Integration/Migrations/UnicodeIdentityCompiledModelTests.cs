namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Executes Unicode identity boundaries with the actual provider-generated C# model.</summary>
public abstract class UnicodeIdentityCompiledModelTests : ProviderTest
{
    private readonly MigrationFixture _fixture;

    /// <summary>Uses the existing native database owner without creating another container fixture.</summary>
    /// <param name="fixture">The shared owner of the selected native engines.</param>
    protected UnicodeIdentityCompiledModelTests(
        IProviderFixture<MigrationFixture> fixture
    ) : base(fixture)
    {
        _fixture = fixture.Value;
    }

    /// <summary>Retains native character-count mappings through real code generation and root/child writes.</summary>
    [EngineFact(
        ExcludedEngines = ["Sqlite", "SqlServer"],
        Reason = "The generated string boundaries are checked on the character-counting providers.")]
    public async Task InsertChildAsync_GeneratedStringMappings_PreserveSupplementaryIdentityBoundary()
    {
        // Arrange
        var engine = Engine;
        await using var database = await _fixture.CreateDatabaseAsync(
            engine,
            qualifySchema: false,
            cancellationToken: TestContext.Current.CancellationToken,
            configureOptions: null,
            configureDesignServices: null);

        await using var design = CreateContext(database, engine);
        var model = CompiledModelTestSupport.Generate(design);
        await using var context = CreateContext(database, engine, model);
        await context.Database.EnsureCreatedAsync(CancellationToken.None);
        var suffix = string.Concat(Enumerable.Repeat("\U0001f600", 7));
        var scope = "s" + suffix;
        var tree = "t" + suffix;
        var hierarchy = context
            .NestedSet<UnicodeIdentityCompiledNode>()
            .ForScope(scope);

        await hierarchy.InsertRootAsync(new UnicodeIdentityCompiledNode { Id = 1 }, tree, CancellationToken.None);

        // Act
        await hierarchy.InsertChildAsync(new UnicodeIdentityCompiledNode { Id = 2 }, 1, CancellationToken.None);

        // Assert
        var stored = await context
            .Set<UnicodeIdentityCompiledNode>()
            .AsNoTracking()
            .OrderBy(value => value.Id)
            .ToArrayAsync(CancellationToken.None);

        Assert.Same(model, context.Model);
        Assert.Equal(2, stored.Length);
        Assert.All(stored, value => Assert.Equal(scope, value.Scope));
        Assert.All(stored, value => Assert.Equal(tree, value.TreeId));
        Assert.Equal(1, stored[1].ParentId);
        Assert.Equal((1L, 4L, 0), (stored[0].Left, stored[0].Right, stored[0].Depth));
        Assert.Equal((2L, 3L, 1), (stored[1].Left, stored[1].Right, stored[1].Depth));
    }

    /// <summary>Rejects a real scalar overflow for either generated-model identity before reserving a tree.</summary>
    /// <param name="scopeRole">Whether the invalid value belongs to Scope rather than TreeId.</param>
    [EngineTheory(
        ExcludedEngines = ["Sqlite", "SqlServer"],
        Reason = "The generated string boundaries are checked on the character-counting providers.")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InsertRootAsync_GeneratedStringMappings_RejectScalarOverflow(
        bool scopeRole
    )
    {
        // Arrange
        var engine = Engine;
        await using var database = await _fixture.CreateDatabaseAsync(
            engine,
            qualifySchema: false,
            cancellationToken: TestContext.Current.CancellationToken,
            configureOptions: null,
            configureDesignServices: null);

        await using var design = CreateContext(database, engine);
        var model = CompiledModelTestSupport.Generate(design);
        await using var context = CreateContext(database, engine, model);
        var overflow = string.Concat(Enumerable.Repeat("\U0001f600", 9));
        var hierarchy = context
            .NestedSet<UnicodeIdentityCompiledNode>()
            .ForScope(
                scopeRole
                    ? overflow
                    : "scope");

        // Act
        var error = await Record.ExceptionAsync(() => hierarchy.InsertRootAsync(
            new UnicodeIdentityCompiledNode { Id = 1 },
            scopeRole
                ? "tree"
                : overflow,
            CancellationToken.None));

        // Assert
        Assert.Equal(
            scopeRole
                ? "Scope"
                : "TreeId",
            Assert.IsType<ArgumentException>(error)
                .ParamName);

        Assert.Same(model, context.Model);
        Assert.Equal(
            ConnectionState.Closed,
            context.Database.GetDbConnection()
                .State);

        Assert.Null(context.Database.CurrentTransaction);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    /// <summary>Uses the real fixture connection with the exact supplied runtime model when present.</summary>
    private static UnicodeIdentityCompiledContext CreateContext(
        MigrationDatabase database,
        string engine,
        IModel? model = null
    )
    {
        using var source = database.CreateContext();
        var connection = source.Database.GetConnectionString()!;
        var options = new DbContextOptionsBuilder<UnicodeIdentityCompiledContext>();

        if (engine == "PostgreSql")
        {
            options.UseNpgsql(
                connection,
                provider => provider
                    .SetPostgresVersion(DatabaseTestTargets.PostgreSql)
                    .CommandTimeout(0)
                    .UseNestedSets());
        }
        else
        {
            options.UseMySql(
                connection,
                engine == "MariaDb"
                    ? DatabaseTestTargets.MariaDb
                    : DatabaseTestTargets.MySql,
                provider => provider.UseNestedSets());
        }

        if (model is not null)
        {
            options.UseModel(model);
        }

        return new UnicodeIdentityCompiledContext(options.Options);
    }
}

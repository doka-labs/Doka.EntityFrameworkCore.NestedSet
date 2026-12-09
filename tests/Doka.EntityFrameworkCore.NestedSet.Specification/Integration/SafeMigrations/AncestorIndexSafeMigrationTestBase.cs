using Doka.EntityFrameworkCore.SafeMigrations;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Provides the databases, operations and catalog reads of the ancestor-index SafeMigrations suites.</summary>
public abstract partial class AncestorIndexSafeMigrationTestBase : ProviderTest
{
    private readonly MigrationFixture _fixture;
    private readonly ITestOutputHelper _output;

    /// <summary>Creates independent optional-adapter scenarios on reusable engines.</summary>
    /// <param name="fixture">The ordinary migration fixture.</param>
    /// <param name="output">The retained diagnostic output for known adapter boundaries.</param>
    protected AncestorIndexSafeMigrationTestBase(
        IProviderFixture<MigrationFixture> fixture,
        ITestOutputHelper output
    ) : base(fixture)
    {
        _fixture = fixture.Value;
        _output = output;
    }

    /// <summary>Configures both provider-specific adapter registration paths on an isolated database.</summary>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <param name="engine">The selected database engine.</param>
    protected Task<AncestorIndexDatabase> CreateDatabaseAsync(
        string engine,
        CancellationToken cancellationToken
    ) => AncestorIndexDatabase.CreateAsync(
        _fixture,
        engine,
        cancellationToken: cancellationToken,
        configureOptions: options => SafeMigrationTestServices.ConfigureOptions(options, engine),
        configureDesignServices: SafeMigrationTestServices.ConfigureDesignServices);

    /// <summary>Finds the actual scaffolded safe intent by the complete ordered key definition.</summary>
    protected static SafeMigrationOperation AncestorOperation(
        MigrationChain chain,
        DbContext context,
        int migrationIndex = 0
    ) => Assert.Single(
        chain
            .GetMigration(context, migrationIndex)
            .UpOperations
            .OfType<SafeMigrationOperation>(),
        operation => operation.Intent is EnsureIndexIntent intent
            && intent
                .Definition
                .Keys
                .Select(key => key.Column)
                .SequenceEqual(
                [
                    "tree_scope",
                    AncestorIndexContext.FlagColumn,
                    "tree_id",
                    "right_bound",
                    "left_bound",
                    "entry_id",
                ]));

    /// <summary>Captures complete physical index keys for adversarial before/after comparisons.</summary>
    protected static string[] IndexSignatures(
        MigrationIndex[] indexes
    ) => indexes
        .Select(x => x.Name
            + ":"
            + string.Join(",", x.Columns)
            + ":"
            + string.Join(",", x.Descending)
            + ":"
            + x.IsUnique
            + ":"
            + x.IsOrdinary)
        .Order(StringComparer.Ordinal)
        .ToArray();
}

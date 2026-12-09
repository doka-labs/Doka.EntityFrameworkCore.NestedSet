using System.Text.RegularExpressions;
using Doka.EntityFrameworkCore.SafeMigrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Provides the databases, generated operations and catalog checks of the SafeMigrations suites.</summary>
public abstract partial class SafeMigrationTestBase : ProviderTest
{
    private readonly MigrationFixture _fixture;

    /// <summary>Creates the suite with lazily shared server containers and isolated databases.</summary>
    /// <param name="fixture">The ordinary migration suite's provider-neutral container fixture.</param>
    protected SafeMigrationTestBase(
        IProviderFixture<MigrationFixture> fixture
    ) : base(fixture)
    {
        _fixture = fixture.Value;
    }

    /// <summary>Creates an isolated database with explicitly enabled runtime and design-time adapters.</summary>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <param name="engine">The selected database engine.</param>
    /// <param name="qualifySchema">Whether mappings use an explicit provider schema.</param>
    protected Task<MigrationDatabase> CreateDatabaseAsync(
        string engine,
        bool qualifySchema,
        CancellationToken cancellationToken
    ) => _fixture.CreateDatabaseAsync(
        engine,
        cancellationToken: cancellationToken,
        configureOptions: options => SafeMigrationTestServices.ConfigureOptions(options, engine),
        configureDesignServices: SafeMigrationTestServices.ConfigureDesignServices,
        qualifySchema: qualifySchema);

    /// <summary>Selects the index intents emitted by the compiled scaffolded migration.</summary>
    protected static SafeMigrationOperation[] GetIndexOperations(
        MigrationChain chain,
        DbContext context,
        int migrationIndex = 0
    ) => GetUpOperations(chain, context, migrationIndex)
        .OfType<SafeMigrationOperation>()
        .Where(operation => operation.Intent is EnsureIndexIntent)
        .ToArray();

    /// <summary>Returns the complete ordered Up operation stream for one generated migration.</summary>
    protected static MigrationOperation[] GetUpOperations(
        MigrationChain chain,
        DbContext context,
        int migrationIndex = 0
    ) => chain
        .GetMigration(context, migrationIndex)
        .UpOperations
        .ToArray();

    /// <summary>Normalizes provider quoting and whitespace for semantic check-expression assertions.</summary>
    protected static string NormalizeSql(
        string expression
    ) => Regex.Replace(expression.ToLowerInvariant(), "[\\s\\\"`\\[\\]()]", "", RegexOptions.CultureInvariant);

    /// <summary>Captures names, ordered keys, directions and uniqueness to verify exact catalog preservation.</summary>
    protected static string[] IndexSignatures(
        MigrationIndex[] indexes
    ) => indexes
        .Select(index
            => index.Name
            + ":"
            + index.IsUnique
            + ":"
            + index.IsOrdinary
            + ":"
            + string.Join(",", index.Columns)
            + ":"
            + string.Join(",", index.Descending))
        .Order(StringComparer.Ordinal)
        .ToArray();

    /// <summary>Creates a physical row that violates exactly one of the four generated integer predicates.</summary>
    protected static MigrationNode CreateInvalidCoordinateNode(
        string checkName
    ) => new()
    {
        // WHY: One independent failure per fixture prevents a different CHECK from masking the selected predicate.
        NodeId = 43,
        Scope = 7,
        TreeId = 11,
        Left = checkName == "LeftMin"
            ? 0
            : 1,
        Right = checkName == "RightAfterLeft"
            ? 1
            : 2,
        Depth = checkName == "DepthMin"
            ? -1
            : 0,
        Position = checkName == "PositionMin"
            ? -1
            : 0,
        Payload = "invalid coordinate fixture",
    };

    /// <summary>Captures foreign-key names, ordered column pairs, and delete actions for rollback comparison.</summary>
    protected static string[] ForeignKeySignatures(
        MigrationForeignKey[] foreignKeys
    ) => foreignKeys

        // WHY: Catalog rereads allocate new column lists; their record equality would compare list identities.
        .Select(key => key.Name
            + ":"
            + string.Join(",", key.DependentColumns)
            + ":"
            + string.Join(",", key.PrincipalColumns)
            + ":"
            + key.DeleteAction)
        .Order(StringComparer.Ordinal)
        .ToArray();
}

using Doka.EntityFrameworkCore.SafeMigrations;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SafeMigrationTestBase
{
    /// <summary>Asserts the exact current-model indexes using the actual physical catalog.</summary>
    protected static void AssertCurrentIndexes(
        string engine,
        MigrationIndex[] indexes
    )
    {
        Assert.Equal(
            engine == "PostgreSql"
                ? 8
                : 7,
            indexes.Length);

        Assert.Single(indexes, index => index.IsUnique && index.Columns.SequenceEqual(["tree_scope", "entry_id"]));
        Assert.All(
            indexes,
            index => Assert.Equal(
                engine != "PostgreSql" || index.IsUnique || index.Name == "application_payload_lookup",
                index.IsOrdinary));

        string[] expected =
        [
            "entry_payload",
            "tree_scope,entry_id",
            "tree_scope,parent_entry",
            "tree_scope,tree_id,left_bound",
            "tree_scope,tree_id,parent_entry,entry_payload,entry_category,entry_id",
            "tree_scope,tree_id,parent_entry,sibling_position",
            "tree_scope,tree_id,right_bound",
        ];

        Assert.Equal(
            engine == "PostgreSql"
                ? expected
                    .Append("tree_scope,entry_id,parent_entry")
                    .Order(StringComparer.Ordinal)
                : expected,
            indexes
                .Select(index => string.Join(",", index.Columns))
                .Order(StringComparer.Ordinal));

        var order = Assert.Single(
            indexes,
            index => index.Columns.SequenceEqual(
            [
                "tree_scope",
                "tree_id",
                "parent_entry",
                "entry_payload",
                "entry_category",
                "entry_id",
            ]));

        Assert.Equal<bool>(
            [
                false,
                false,
                false,
                false,
                true,
                false,
            ],
            order.Descending);
    }

    /// <summary>Asserts the exact historical index catalog restored by a generated Down migration.</summary>
    protected static void AssertBaselineIndexes(
        MigrationIndex[] indexes
    )
    {
        Assert.Equal(5, indexes.Length);
        Assert.Single(indexes, index => index.IsUnique && index.Columns.SequenceEqual(["tree_scope", "entry_id"]));
        Assert.All(indexes, index => Assert.True(index.IsOrdinary));
        Assert.Equal(
            [
                "entry_payload",
                "tree_scope,entry_id",
                "tree_scope,left_bound",
                "tree_scope,parent_entry,sibling_position",
                "tree_scope,right_bound",
            ],
            indexes
                .Select(index => string.Join(",", index.Columns))
                .Order(StringComparer.Ordinal));
    }

    /// <summary>Asserts every index intent required by a fresh current-model migration.</summary>
    protected static void AssertFreshIndexOperations(
        string engine,
        SafeMigrationOperation[] operations
    ) => AssertIndexOperations(
        engine,
        operations,
        [
            "entry_payload",
            "tree_scope,parent_entry",
            "tree_scope,tree_id,left_bound",
            "tree_scope,tree_id,parent_entry,entry_payload,entry_category,entry_id",
            "tree_scope,tree_id,parent_entry,sibling_position",
            "tree_scope,tree_id,right_bound",
        ]);

    /// <summary>Asserts every index intent introduced by the current tree-identity upgrade.</summary>
    protected static void AssertUpgradeIndexOperations(
        string engine,
        SafeMigrationOperation[] operations
    ) => AssertIndexOperations(
        engine,
        operations,
        [
            "tree_scope,parent_entry",
            "tree_scope,tree_id,left_bound",
            "tree_scope,tree_id,parent_entry,entry_payload,entry_category,entry_id",
            "tree_scope,tree_id,parent_entry,sibling_position",
            "tree_scope,tree_id,right_bound",
        ]);

    /// <summary>Compares SafeMigrations intents by their complete ordered physical key columns.</summary>
    private static void AssertIndexOperations(
        string engine,
        SafeMigrationOperation[] operations,
        string[] expectedColumns
    )
    {
        var actualColumns = operations
            .Select(operation => string.Join(
                ",",
                ((EnsureIndexIntent)operation.Intent).Definition.Keys.Select(key => key.Column)))
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            (engine == "PostgreSql"
                ? expectedColumns.Append("tree_scope,entry_id,parent_entry")
                : expectedColumns).Order(StringComparer.Ordinal),
            actualColumns);

        Assert.All(
            operations,
            operation =>
            {
                var definition = ((EnsureIndexIntent)operation.Intent).Definition;
                var columns = definition
                    .Keys
                    .Select(key => key.Column)
                    .ToArray();

                var expectedFilter = engine == "PostgreSql"
                    ? columns.SequenceEqual(["tree_scope", "parent_entry"])
                        ? "parent_entry IS NOT NULL"
                        : columns.SequenceEqual(["tree_scope", "entry_id", "parent_entry"])
                            ? "parent_entry IS NULL"
                            : columns.Contains("tree_id", StringComparer.Ordinal)
                                ? "tree_id IS NOT NULL"
                                : null
                    : null;

                Assert.Equal(expectedFilter, definition.Filter);
            });
    }

    /// <summary>Asserts checks, the scoped self-reference, and Int64 coordinate storage in the real catalog.</summary>
    protected static void AssertCurrentPhysicalContract(
        string engine,
        MigrationIndex[] indexes,
        MigrationCheck[] checks,
        MigrationForeignKey[] foreignKeys,
        IReadOnlyDictionary<string, string> columnTypes
    )
    {
        AssertCurrentIndexes(engine, indexes);
        Assert.Equal(4, checks.Length);
        Assert.Contains(
            checks,
            check => check.Name.Contains("LeftMin", StringComparison.Ordinal)
                && NormalizeSql(check.Expression)
                    .Contains("left_bound>=1", StringComparison.Ordinal));

        Assert.Contains(
            checks,
            check => check.Name.Contains("RightAfterLeft", StringComparison.Ordinal)
                && NormalizeSql(check.Expression)
                    .Contains("right_bound>left_bound", StringComparison.Ordinal));

        Assert.Contains(
            checks,
            check => check.Name.Contains("DepthMin", StringComparison.Ordinal)
                && NormalizeSql(check.Expression)
                    .Contains("entry_depth>=0", StringComparison.Ordinal));

        Assert.Contains(
            checks,
            check => check.Name.Contains("PositionMin", StringComparison.Ordinal)
                && NormalizeSql(check.Expression)
                    .Contains("sibling_position>=0", StringComparison.Ordinal));

        var parent = Assert.Single(foreignKeys);
        Assert.Equal(["tree_scope", "parent_entry"], parent.DependentColumns);
        Assert.Equal(["tree_scope", "entry_id"], parent.PrincipalColumns);
        Assert.True(
            parent
                .DeleteAction
                .Replace('_', ' ')
                .ToUpperInvariant() is "NO ACTION" or "RESTRICT");

        var expectedInteger = engine == "Sqlite"
            ? "integer"
            : "bigint";

        Assert.Equal(expectedInteger, columnTypes["left_bound"], ignoreCase: true);
        Assert.Equal(expectedInteger, columnTypes["right_bound"], ignoreCase: true);
        Assert.Equal(expectedInteger, columnTypes["sibling_position"], ignoreCase: true);
    }
}

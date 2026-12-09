using System.Runtime.ExceptionServices;
using System.Text;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Writes query-plan and command evidence for independent shared and provider-local suites.</summary>
internal static class QueryPlanTestSupport
{
    /// <summary>Gets the directory that keeps provider plans outside source control for inspection.</summary>
    internal static string EvidenceDirectory { get; } = Path.Combine(Path.GetTempPath(), "doka-nestedset-query-plans");

    /// <summary>Releases every table owned by a native-key fixture after successful, failed or canceled work.</summary>
    /// <param name="context">The still-live context whose relational model contains only case-owned tables.</param>
    /// <param name="operationFailure">The original work failure, retained alongside any cleanup failures.</param>
    /// <returns>A protected completion that attempts each independent owned table exactly once.</returns>
    internal static async Task DropOwnedTablesAsync(
        DbContext context,
        Exception? operationFailure
    )
    {
        var sql = context.GetService<ISqlGenerationHelper>();
        List<Exception>? failures = null;

        foreach (var table in context.Model.GetRelationalModel()
            .Tables)
        {
            try
            {
                // WHY: The operation's token may already be canceled. Every independent owned table must
                // still be released, including tables following a failing DROP.
                // Only provider-delimited model identifiers enter this statement; application values do not.
                var statement = "DROP TABLE IF EXISTS " + sql.DelimitIdentifier(table.Name, table.Schema);
                await context.Database.ExecuteSqlRawAsync(statement, CancellationToken.None);
            }
            catch (Exception failure)
            {
                failures ??= operationFailure is null
                    ? []
                    : [operationFailure];

                failures.Add(failure);
            }
        }

        if (failures is null)
        {
            return;
        }

        if (failures.Count == 1)
        {
            ExceptionDispatchInfo
                .Capture(failures[0])
                .Throw();
        }

        throw new AggregateException("Native-key comparison and owned table cleanup failed.", failures);
    }

    /// <summary>Completes fixture evidence and cleanup without losing either operation's failures.</summary>
    /// <param name="writeEvidence">The class-owned evidence writer, invoked before resource cleanup.</param>
    /// <param name="cleanup">
    /// The cleanup task, including every owned resource when using <c>Task.WhenAll</c>.
    /// </param>
    /// <returns>A completion that retains one original failure or aggregates every operation failure.</returns>
    internal static async ValueTask CompleteFixtureAsync(
        Func<Task> writeEvidence,
        Func<Task> cleanup
    )
    {
        // WHY: Teardown must attempt both evidence retention and every resource release after canceled work.
        List<Exception>? failures = null;
        await CompleteAsync(writeEvidence);
        await CompleteAsync(cleanup);

        if (failures is null)
        {
            return;
        }

        if (failures.Count == 1)
        {
            ExceptionDispatchInfo
                .Capture(failures[0])
                .Throw();
        }

        throw new AggregateException("Query-plan fixture evidence and resource cleanup failed.", failures);

        async Task CompleteAsync(
            Func<Task> operation
        )
        {
            Task? pending = null;

            try
            {
                pending = operation();
                await pending;
            }
            catch (Exception failure)
            {
                failures ??= [];

                if (pending?.Exception is { } fault)
                {
                    // WHY: Await exposes one WhenAll failure, while the task retains every owned cleanup failure.
                    // Do not Flatten: one explicitly thrown AggregateException must retain its own identity.
                    failures.AddRange(fault.InnerExceptions);
                }
                else
                {
                    failures.Add(failure);
                }
            }
        }
    }

    /// <summary>
    /// Gives the optimizer current seed distributions without waiting for background statistics collection.
    /// </summary>
    /// <param name="context">The context that runs the database work.</param>
    /// <param name="engine">The database engine, which selects the statistics command.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    internal static Task RefreshStatisticsAsync<TEntity>(
        DbContext context,
        string engine,
        CancellationToken cancellationToken
    )
        where TEntity : class
    {
        var entity = context.Model.FindEntityType(typeof(TEntity))!;
        var sql = context.GetService<ISqlGenerationHelper>();
        var table = sql.DelimitIdentifier(entity.GetTableName()!, entity.GetSchema());

        if (engine == "SqlServer")
        {
            return RefreshSqlServerStatisticsAsync(context, sql, table, cancellationToken: cancellationToken);
        }

        // WHY: Fresh PostgreSQL tables otherwise estimated two scope rows where the probe seeded two hundred.
        // Keep statistics preparation outside measured queries and restrict it to this case's owned table.
        var statement = engine switch
        {
            "MySql" or "MariaDb" => "ANALYZE TABLE " + table,
            _ => "ANALYZE " + table,
        };

        return context.Database.ExecuteSqlRawAsync(statement, cancellationToken);
    }

    /// <summary>Refreshes each statistic on one owned SQL Server table as an independent operation.</summary>
    /// <param name="context">
    /// The fixture context whose explicitly configured command settings remain authoritative.
    /// </param>
    /// <param name="sql">The configured provider's identifier delimiter.</param>
    /// <param name="table">
    /// The fully delimited mapped table, bound as a value when resolving its object identity.
    /// </param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    /// <returns>A task completing after every owned statistic has been refreshed using FULLSCAN.</returns>
    private static async Task RefreshSqlServerStatisticsAsync(
        DbContext context,
        ISqlGenerationHelper sql,
        string table,
        CancellationToken cancellationToken
    )
    {
        // WHY: Enumerating the same objects preserves exact FULLSCAN distributions while keeping each
        // independent refresh observable instead of combining every index and column scan in one statement.
        var statistics = await context
            .Database
            .SqlQueryRaw<string>(
                "SELECT [name] AS [Value] FROM [sys].[stats] "
                + "WHERE [object_id] = OBJECT_ID({0}) ORDER BY [stats_id]",
                table)
            .ToArrayAsync(cancellationToken);

        if (statistics.Length == 0)
        {
            // WHY: Every mapped fixture table has a key statistic. Missing visibility or table identity
            // must fail rather than silently qualifying a table whose distributions were never refreshed.
            throw new InvalidOperationException("No statistics are visible for the owned SQL Server fixture table.");
        }

        foreach (var statistic in statistics)
        {
            // WHY: Only mapped/catalog identifiers enter this statement, and both use the provider delimiter.
            var statement = "UPDATE STATISTICS " + table + " " + sql.DelimitIdentifier(statistic) + " WITH FULLSCAN";
            await context.Database.ExecuteSqlRawAsync(statement, cancellationToken);
        }
    }

    /// <summary>
    /// Obtains actual execution plans while retaining the mapped parameter values of the original query.
    /// </summary>
    /// <param name="context">The context that runs the database work.</param>
    /// <param name="probe">Holds the captured command to explain.</param>
    /// <param name="index">The position of the command among the captured commands.</param>
    /// <param name="engine">The database engine, which selects the plan command.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    internal static async Task<string> ExplainAsync(
        DbContext context,
        EnterpriseProbe probe,
        int index,
        string engine,
        CancellationToken cancellationToken
    )
    {
        await context.Database.OpenConnectionAsync(cancellationToken);
        await using var command = context
            .Database
            .GetDbConnection()
            .CreateCommand();

        // WHY: Actual-plan replay completes the observed query before returning its first row. An inherited
        // diagnostic timeout would impose a machine-speed gate; explicit caller settings remain authoritative.
        command.CommandTimeout = context.Database.GetCommandTimeout() ?? 0;
        var sql = probe.Commands[index];
        command.CommandText = engine switch
        {
            "PostgreSql" => "EXPLAIN (ANALYZE, BUFFERS, FORMAT JSON) " + sql,

            // WHY: Const lookups disappear from MySQL's runtime TREE once fetched during optimization.
            // Retain JSON access-path metadata alongside the actual runtime plan to verify those primary-key reads.
            // MySQL 9.x writes the access-path JSON format by default; the plan readers read format version 1,
            // which MySQL 8.4 writes by default and every supported MySQL line still offers.
            // https://dev.mysql.com/doc/refman/9.7/en/server-system-variables.html#sysvar_explain_json_format_version
            "MySql" => "SET SESSION explain_json_format_version = 1; EXPLAIN FORMAT=JSON "
                + sql
                + "; EXPLAIN ANALYZE FORMAT=TREE "
                + sql
                + "; SHOW WARNINGS",
            "MariaDb" => "ANALYZE FORMAT=JSON " + sql,
            "SqlServer" => "SET STATISTICS XML ON; " + sql + "; SET STATISTICS XML OFF;",
            _ => "EXPLAIN QUERY PLAN " + sql,
        };

        foreach (var parameter in probe.ParameterBindings[index])
        {
            command.Parameters.Add(parameter);
        }

        var plan = new StringBuilder();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        do
        {
            var mySqlWarnings = engine == "MySql"
                && reader.FieldCount == 3
                && reader
                    .GetName(0)
                    .Equals("Level", StringComparison.OrdinalIgnoreCase)
                && reader
                    .GetName(1)
                    .Equals("Code", StringComparison.OrdinalIgnoreCase)
                && reader
                    .GetName(2)
                    .Equals("Message", StringComparison.OrdinalIgnoreCase);

            while (await reader.ReadAsync(cancellationToken))
            {
                if (mySqlWarnings)
                {
                    // WHY: MySQL can return a partial TREE after cancellation instead of throwing.
                    // Its warning is decisive even when the plan's counters look structurally valid.
                    if (reader.GetInt32(1) == 1317)
                    {
                        throw new InvalidOperationException(
                            "MySQL query-plan replay was interrupted (warning "
                            + "1317); partial execution is not complete evidence.");
                    }

                    continue;
                }

                // WHY: SQL Server first returns the actual SELECT results, then a separate XML plan result set.
                if (engine == "SqlServer"
                    && !reader
                        .GetName(0)
                        .Contains("Showplan", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                plan.AppendLine(
                    reader.GetString(
                        engine == "Sqlite"
                            ? 3
                            : 0));
            }
        } while (await reader.NextResultAsync(cancellationToken));

        return plan.ToString();
    }

    /// <summary>
    /// Retains provider plans outside source control for inspection; the tests assert the plans themselves.
    /// </summary>
    /// <param name="name">The file name of the evidence, without extension.</param>
    /// <param name="evidence">The plan texts to write.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    internal static async Task WriteEvidenceAsync(
        string name,
        IReadOnlyList<string> evidence,
        CancellationToken cancellationToken
    )
    {
        var directory = EvidenceDirectory;
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(
            Path.Combine(directory, name + ".txt"),
            string.Join("\n\n", evidence),
            cancellationToken);
    }
}

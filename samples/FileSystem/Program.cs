namespace Doka.EntityFrameworkCore.NestedSet.Samples.FileSystem;

/// <summary>Runs independently initialized folder scenarios or inspects previously persisted results.</summary>
internal static class Program
{
    /// <summary>Gets the independently selectable demonstrations in their introductory order.</summary>
    internal static IReadOnlyList<string> Scenarios { get; } =
    [
        "queries",
        "rename",
        "move",
        "delete",
        "bulk",
        "maintenance",
        "rejected",
    ];

    /// <summary>Validates the command, prepares only the owned database, and runs the selected flow.</summary>
    /// <param name="args">The sample options shown by --help.</param>
    /// <returns>Zero on success, one on failure, or 130 when Ctrl+C cancels the invocation.</returns>
    public static async Task<int> Main(
        string[] args
    )
    {
        using var cancellation = new SampleCancellation();

        return await RunAsync(args, Console.Out, Console.Error, null, cancellation.Token);
    }

    /// <summary>Runs one invocation using caller-owned output and an explicit optional SQLite directory.</summary>
    /// <param name="args">The sample options shown by --help.</param>
    /// <param name="output">The writer receiving the endpoint and completion lines.</param>
    /// <param name="error">The writer receiving failures without changing the process console.</param>
    /// <param name="sqliteDirectory">The owned SQLite directory, or null for the documented console default.</param>
    /// <param name="cancellationToken">Cancels forward work while preserving required resource cleanup.</param>
    /// <returns>Zero on success, one on failure, or 130 when the invocation is canceled.</returns>

    // WHY: The sample tests call this entry point; the FileSystem package consumer links this file without them.
    // ReSharper disable once MemberCanBePrivate.Global
    internal static async Task<int> RunAsync(
        string[] args,
        TextWriter output,
        TextWriter error,
        string? sqliteDirectory,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(error);

        try
        {
            var command = SampleCommand.Parse(args, Scenarios);

            if (command.Help)
            {
                await PrintHelpAsync(cancellationToken);

                return 0;
            }

            await using var server = await SampleServer.StartAsync(command.Provider, cancellationToken);
            var configuration = SampleDatabaseConfiguration.Create(
                "filesystem",
                command.Provider,
                server.ConnectionString,
                sqliteDirectory);

            await SampleConsole.WriteLineAsync(output, configuration.Description, cancellationToken);

            if (command.Inspect)
            {
                await using var inspection = CreateContext(configuration, readOnly: true);
                await SampleDatabase.EnsureAvailableForInspectionAsync(inspection, cancellationToken);
                await FolderDisplay.StoredTreesAsync(inspection, command.Details, cancellationToken);

                return 0;
            }

            await using (var preparation = CreateContext(configuration))
            {
                await SampleDatabase.PrepareAsync(preparation, configuration, command.Reset, cancellationToken);
            }

            var selected = command.Scenario == "all"
                ? Scenarios
                : [command.Scenario];

            // WHY: The scenario list is indexable and runs in the documented introductory order.
            // ReSharper disable once ForCanBeConvertedToForeach
            // ReSharper disable once LoopCanBeConvertedToQuery
            for (var scenarioIndex = 0; scenarioIndex < selected.Count; scenarioIndex++)
            {
                var scenario = selected[scenarioIndex];

                // WHY: Each scenario owns its tracker and deterministic forest; all does not rely on previous state.
                await using var context = CreateContext(configuration);
                await RunScenarioAsync(context, scenario, command.Details, cancellationToken);
            }

            await SampleConsole.WriteLineAsync(
                output,
                "Selected FileSystem scenarios passed. Results remain stored; use --inspect to view them.",
                cancellationToken);

            return 0;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await error.WriteLineAsync(
                "FileSystem canceled; persisted results remain available.".AsMemory(),
                CancellationToken.None);

            return 130;
        }
        catch (Exception exception) when (exception is ArgumentException
            or InvalidOperationException
            or DbException
            or IOException)
        {
            await error.WriteLineAsync($"FileSystem failed: {exception.Message}".AsMemory(), CancellationToken.None);

            return 1;
        }
    }

    /// <summary>Selects the context type whose checked-in migrations match the chosen provider.</summary>
    private static FileSystemContext CreateContext(
        SampleDatabaseConfiguration configuration,
        bool readOnly = false
    ) => configuration.Provider == SampleProvider.Sqlite
        ? new FileSystemSqliteContext(configuration.CreateOptions<FileSystemSqliteContext>(readOnly))
        : new FileSystemContext(configuration.CreateOptions<FileSystemContext>(readOnly));

    /// <summary>Dispatches one small domain flow without a separate scenario framework.</summary>
    private static Task RunScenarioAsync(
        FileSystemContext context,
        string scenario,
        bool details,
        CancellationToken cancellationToken
    ) => scenario switch
    {
        "queries" => QueryScenario.RunAsync(context, details, cancellationToken),
        "rename" => RenameScenario.RunAsync(context, details, cancellationToken),
        "move" => MoveScenario.RunAsync(context, details, cancellationToken),
        "delete" => DeleteScenario.RunAsync(context, details, cancellationToken),
        "bulk" => BulkScenario.RunAsync(context, details, cancellationToken),
        "maintenance" => MaintenanceScenario.RunAsync(context, details, cancellationToken),
        "rejected" => RejectedOperationScenario.RunAsync(context, details, cancellationToken),
        _ => throw new ArgumentException("The scenario is not implemented.", nameof(scenario)),
    };

    /// <summary>Explains the command contract without resolving an endpoint or touching a database.</summary>
    private static async Task PrintHelpAsync(
        CancellationToken cancellationToken
    )
    {
        await SampleConsole.WriteLineAsync(
            "FileSystem: independent unscoped folder trees with Doka.",
            cancellationToken);

        await SampleConsole.WriteLineAsync(
            "Usage: dotnet run --project samples/FileSystem -- [--provider mariadb|mysql|sqlite]",
            cancellationToken);

        await SampleConsole.WriteLineAsync(
            "       [--scenario NAME|all] [--reset] [--details] | --inspect [--details] | --help",
            cancellationToken);

        await SampleConsole.WriteLineAsync(
            $"Scenarios: {string.Join(", ", Scenarios)}; default: all.",
            cancellationToken);

        await SampleConsole.WriteLineAsync(
            "Provider default: mariadb. --reset recreates only nestedset_sample_filesystem.",
            cancellationToken);

        await SampleConsole.WriteLineAsync(
            "A repeated run requires --reset. --inspect performs reads only.",
            cancellationToken);
    }
}

namespace Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests;

/// <summary>Packs the six packages once and builds isolated consumers against them.</summary>
/// <remarks>
/// WHY: Only a consumer that sees nothing but the packages shows what a package really delivers: its dependencies
/// and its public API. The consumers get their own directory with a handful of configuration files, their own
/// package feed and their own global packages folder, so neither the sources nor a package cache of the machine can
/// stand in for a package.
/// </remarks>
[UsedImplicitly]
public sealed class PackedPackages : IAsyncDisposable
{
    private const string ConsumerRoot = "eng/package-consumer";
    private const string NuGetOrg = "https://api.nuget.org/v3/index.json";

    // WHY: These are all the files a consumer gets from the repository. Central package versions, the sources and
    // the tests stay out, so a consumer resolves every version from the packages alone.
    private static readonly string[] s_stagedFiles =
    [
        ".editorconfig",
        "Directory.Build.props",
        "NuGet.config",
        "global.json",
        "eng/Directory.Build.props",
        ConsumerRoot + "/Directory.Build.props",
        ConsumerRoot + "/Shared/ConsumerContext.cs",
        ConsumerRoot + "/Shared/Node.cs",
    ];

    private readonly ConcurrentDictionary<string, Lazy<Task<ConsumerCell>>> _cells = new(StringComparer.Ordinal);
    private readonly string _repositoryRoot = FindRepositoryRoot();
    private readonly Lazy<Task<PackedPackagesStaging>> _staging;

    /// <summary>Creates the fixture without packing anything.</summary>
    public PackedPackages()
    {
        // WHY: The shared work runs without the token of the test that happens to ask first; a canceled test stops
        // waiting, and the next test finds the work complete instead of half done.
        _staging = new Lazy<Task<PackedPackagesStaging>>(() => StageAsync(CancellationToken.None));
    }

    /// <summary>Gets the root of the repository whose packages are tested.</summary>
    internal string RepositoryRoot => _repositoryRoot;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (!_staging.IsValueCreated)
        {
            return;
        }

        // WHY: The directory is removed after the shared work ended, whether it succeeded or not; a consumer still
        // restoring into it would otherwise recreate it.
        var pending = _cells
            .Values
            .Select(static cell => (Task)cell.Value)
            .Append(_staging.Value);

        await Task.WhenAll(
            pending.Select(static task => task.ContinueWith(
                static _ => { },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default)));

        if (_staging.Value.IsCompletedSuccessfully)
        {
            Directory.Delete((await _staging.Value).Root, recursive: true);
        }
    }

    /// <summary>Packs the packages and stages the configuration on the first call.</summary>
    /// <param name="cancellationToken">Cancels the wait of this caller; the shared work keeps going.</param>
    /// <returns>The staging directory and what was read from the repository.</returns>
    internal Task<PackedPackagesStaging> GetStagingAsync(
        CancellationToken cancellationToken
    ) => _staging.Value.WaitAsync(cancellationToken);

    /// <summary>Restores, builds and runs one consumer on the first call for it.</summary>
    /// <param name="consumer">The consumer of <see cref="PackageConsumerProfile" />.</param>
    /// <param name="cancellationToken">Cancels the wait of this caller; the shared work keeps going.</param>
    /// <returns>What happened in each step.</returns>
    internal Task<ConsumerCell> GetCellAsync(
        string consumer,
        CancellationToken cancellationToken
    ) => _cells
        .GetOrAdd(consumer, key => new Lazy<Task<ConsumerCell>>(() => BuildCellAsync(key, CancellationToken.None)))
        .Value
        .WaitAsync(cancellationToken);

    /// <summary>Finds the repository root above the test application.</summary>
    /// <returns>The directory that contains global.json and the src directory.</returns>
    /// <exception cref="InvalidOperationException">No such directory exists above the application.</exception>
    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
            directory is not null;
            directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "global.json"))
                && Directory.Exists(Path.Combine(directory.FullName, "src")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("The repository root was not found above the test application.");
    }

    private static Task<TestProcessResult> RunDotNetAsync(
        string workingDirectory,
        IReadOnlyList<string> arguments,
        IReadOnlyDictionary<string, string?>? environment,
        CancellationToken cancellationToken
    )
    {
        // WHY: Package audit and analyzers run as strictly as in a release build, also on a developer machine.
        Dictionary<string, string?> childEnvironment = new(StringComparer.Ordinal)
        {
            ["ContinuousIntegrationBuild"] = "true",
            ["DOTNET_CLI_UI_LANGUAGE"] = "en-US",
        };

        foreach (var (name, value) in environment ?? new Dictionary<string, string?>())
        {
            childEnvironment[name] = value;
        }

        return TestProcess.RunAsync(
            Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet",
            arguments,
            workingDirectory,
            childEnvironment,
            cancellationToken);
    }

    private static TestProcessResult RequireSuccess(
        TestProcessResult result,
        string step
    ) => result.ExitCode == 0
        ? result
        : throw new InvalidOperationException($"{step} failed with exit code {result.ExitCode}:\n{result.Output}");

    private async Task<PackedPackagesStaging> StageAsync(
        CancellationToken cancellationToken
    )
    {
        var root = Directory.CreateTempSubdirectory("nestedset-consumer-")
            .FullName;

        try
        {
            var feed = Directory.CreateDirectory(Path.Combine(root, "feed"))
                .FullName;

            // WHY: A version no feed and no package cache can know makes sure the consumers get these packages.
            var version = $"0.0.0-test-{Guid.NewGuid():N}";

            foreach (var package in PackageConsumerProfile.PackageIds)
            {
                RequireSuccess(
                    await RunDotNetAsync(
                        _repositoryRoot,
                        [
                            "pack",
                            $"src/{package}/{package}.csproj",
                            "--configuration",
                            "Release",
                            "--no-build",
                            "--no-restore",
                            "--output",
                            feed,
                            "-p:PackageVersion=" + version,
                        ],
                        environment: null,
                        cancellationToken),
                    "dotnet pack " + package);
            }

            foreach (var file in s_stagedFiles)
            {
                var target = Path.Combine(root, file);
                Directory.CreateDirectory(Path.GetDirectoryName(target) ?? root);
                File.Copy(Path.Combine(_repositoryRoot, file), target);
            }

            return new PackedPackagesStaging(
                root,
                feed,
                Path.Combine(root, "packages"),
                version,
                CentralVersions.Read(Path.Combine(_repositoryRoot, "Directory.Packages.props")));
        }
        catch
        {
            Directory.Delete(root, recursive: true);

            throw;
        }
    }

    private string StageConsumer(
        PackedPackagesStaging staging,
        string consumer
    )
    {
        var source = Path.Combine(_repositoryRoot, ConsumerRoot, consumer);
        var target = Directory.CreateDirectory(Path.Combine(staging.Root, ConsumerRoot, consumer))
            .FullName;

        // WHY: The consumer gets its project file and its sources; the lock file of the source build stays behind,
        // because the package graph is another one.
        foreach (var file in Directory
            .GetFiles(source, "*.cs")
            .Concat(Directory.GetFiles(source, "*.csproj")))
        {
            File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
        }

        return Directory
            .GetFiles(target, "*.csproj")
            .Single();
    }

    private async Task<ConsumerCell> BuildCellAsync(
        string consumer,
        CancellationToken cancellationToken
    )
    {
        var staging = await _staging.Value;
        var project = StageConsumer(staging, consumer);
        string[] properties =
        [
            "-p:NestedSetPackageConsumerMode=Package",
            "-p:NestedSetPackageVersion=" + staging.Version,
            "-p:NestedSetRepositoryRoot=" + _repositoryRoot,
            "-p:TestcontainersPackageVersion=" + staging.Versions.Packages["Testcontainers.MySql"],
        ];

        var cell = new ConsumerCell
        {
            Restore = await RunDotNetAsync(
                staging.Root,
                [
                    "restore",
                    project,
                    "--packages",
                    staging.Packages,
                    "--source",
                    staging.Feed,
                    "--source",
                    NuGetOrg,
                    "--disable-parallel",
                    .. properties,
                ],
                environment: null,
                cancellationToken),
        };

        if (cell.Restore.ExitCode != 0)
        {
            return cell;
        }

        var assets = RequireSuccess(
            await RunDotNetAsync(
                staging.Root,
                ["msbuild", project, "-p:Configuration=Release", "-getProperty:ProjectAssetsFile", .. properties],
                environment: null,
                cancellationToken),
            "dotnet msbuild -getProperty:ProjectAssetsFile");

        cell.AssetsFile = assets
            .Output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Last();

        cell.Build = await RunDotNetAsync(
            staging.Root,
            ["build", project, "--configuration", "Release", "--no-restore", "--disable-build-servers", .. properties],
            environment: null,
            cancellationToken);

        if (cell.Build.ExitCode != 0)
        {
            return cell;
        }

        var sqliteDirectory = Directory.CreateDirectory(Path.Combine(staging.Root, "sqlite", consumer))
            .FullName;

        cell.Run = await RunDotNetAsync(
            staging.Root,
            [
                "run",
                "--project",
                project,
                "--configuration",
                "Release",
                "--no-build",
                "--no-restore",
                .. properties,
                .. PackageConsumerProfile.RunArguments(consumer),
            ],
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["NESTEDSET_SAMPLE_SQLITE_DIRECTORY"] = sqliteDirectory,
            },
            cancellationToken);

        return cell;
    }
}

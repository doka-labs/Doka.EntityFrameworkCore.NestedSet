namespace Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests;

/// <summary>Verifies what the packed packages contain and deliver to projects that consume nothing but them.</summary>
/// <remarks>
/// WHY: The consumers restore into one packages folder and build in one directory tree; the tests of one class run
/// one after another, and the fixture builds each consumer once.
/// </remarks>
public sealed class PackageConsumerTests : IClassFixture<PackedPackages>
{
    private readonly PackedPackages _packages;

    /// <summary>Receives the packed packages and the consumers built against them.</summary>
    /// <param name="packages">The shared packages fixture.</param>
    public PackageConsumerTests(
        PackedPackages packages
    )
    {
        _packages = packages;
    }

    /// <summary>Supplies every shipped package.</summary>
    public static TheoryData<string> Packages => [.. PackageConsumerProfile.PackageIds];

    /// <summary>Supplies every consumer.</summary>
    public static TheoryData<string> Consumers => [.. PackageConsumerProfile.Consumers];

    /// <summary>
    /// The package ships only its assembly, documentation, license, readme and icon, declares its complete
    /// dependency closure with the reviewed ranges, and its symbols belong to its assembly.
    /// </summary>
    /// <param name="packageId">The shipped package.</param>
    [Theory]
    [MemberData(nameof(Packages))]
    public async Task Pack_Package_MeetsThePackageContract(
        string packageId
    )
    {
        // Arrange
        var staging = await _packages.GetStagingAsync(TestContext.Current.CancellationToken);
        var license = await File.ReadAllBytesAsync(
            Path.Combine(_packages.RepositoryRoot, "LICENSE"),
            TestContext.Current.CancellationToken);

        // Act
        var violations = PackageContract.FindViolations(packageId, staging, license);

        // Assert
        Assert.Empty(violations);
    }

    /// <summary>The consumer resolves the packed packages of its closure, their native providers and nothing else.</summary>
    /// <param name="consumer">The consumer directory.</param>
    [Theory]
    [MemberData(nameof(Consumers))]
    public async Task Restore_Consumer_ResolvesItsPackageClosureAndNothingElse(
        string consumer
    )
    {
        // Arrange
        var staging = await _packages.GetStagingAsync(TestContext.Current.CancellationToken);
        var cell = await _packages.GetCellAsync(consumer, TestContext.Current.CancellationToken);
        var restore = Assert.IsType<TestProcessResult>(cell.Restore);
        Assert.True(restore.ExitCode == 0, restore.Output);
        var assetsFile = Assert.IsType<string>(cell.AssetsFile);

        // Act
        var libraries = ConsumerAssetsContract.ReadLibraries(
            await File.ReadAllTextAsync(assetsFile, TestContext.Current.CancellationToken));

        var violations = ConsumerAssetsContract.FindViolations(consumer, libraries, staging.Version);

        // Assert
        Assert.Empty(violations);
    }

    /// <summary>The consumer restored the exact bytes that were packed, not a package of the same identity.</summary>
    /// <param name="consumer">The consumer directory.</param>
    [Theory]
    [MemberData(nameof(Consumers))]
    public async Task Restore_Consumer_UsesThePackedArchives(
        string consumer
    )
    {
        // Arrange
        var staging = await _packages.GetStagingAsync(TestContext.Current.CancellationToken);
        var cell = await _packages.GetCellAsync(consumer, TestContext.Current.CancellationToken);
        Assert.Equal(
            0,
            Assert.IsType<TestProcessResult>(cell.Restore)
                .ExitCode);

        var expected = PackageConsumerProfile.ExpectedPackages(consumer);

        // Act
        var mismatches = expected
            .Where(id =>
            {
                var name = $"{id}.{staging.Version}.nupkg";
                var cached = Path.Combine(
                    staging.Packages,
                    id.ToLowerInvariant(),
                    staging.Version,
                    name.ToLowerInvariant());

                return !File.Exists(cached)
                    || !File
                        .ReadAllBytes(cached)
                        .AsSpan()
                        .SequenceEqual(File.ReadAllBytes(Path.Combine(staging.Feed, name)));
            })
            .ToArray();

        // Assert
        Assert.Empty(mismatches);
    }

    /// <summary>The consumer compiles against the packaged API and its program verifies the packaged contracts.</summary>
    /// <param name="consumer">The consumer directory.</param>
    [Theory]
    [MemberData(nameof(Consumers))]
    public async Task Run_Consumer_VerifiesThePackagedContracts(
        string consumer
    )
    {
        // Arrange
        var packages = _packages;

        // Act
        var cell = await packages.GetCellAsync(consumer, TestContext.Current.CancellationToken);

        // Assert
        var last = Assert.IsType<TestProcessResult>(cell.Run ?? cell.Build ?? cell.Restore);
        Assert.True(last.ExitCode == 0, last.Output);
        Assert.NotNull(cell.Run);
        Assert.False(string.IsNullOrWhiteSpace(cell.Run.Output));
    }
}

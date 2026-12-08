namespace Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests;

/// <summary>Describes the isolated directory in which consumers restore and build against the packed packages.</summary>
/// <param name="Root">The directory that holds the staged configuration and the consumers.</param>
/// <param name="Feed">The directory that holds the packed packages.</param>
/// <param name="Packages">The global packages folder of the consumers.</param>
/// <param name="Version">The version the packages were packed with.</param>
/// <param name="Versions">The reviewed versions and ranges of the repository.</param>
internal sealed record PackedPackagesStaging(
    string Root,
    string Feed,
    string Packages,
    string Version,
    CentralVersions Versions
);

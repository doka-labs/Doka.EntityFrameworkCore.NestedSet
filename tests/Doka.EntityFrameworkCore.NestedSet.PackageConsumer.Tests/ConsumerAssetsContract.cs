namespace Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests;

/// <summary>Compares the package graph a consumer resolved with what its packages allow.</summary>
internal static class ConsumerAssetsContract
{
    /// <summary>Reads the resolved libraries of a <c>project.assets.json</c> file.</summary>
    /// <param name="assetsJson">The content of the assets file.</param>
    /// <returns>The kind of each library, by <c>id/version</c>.</returns>
    internal static Dictionary<string, string> ReadLibraries(
        string assetsJson
    )
    {
        using var document = JsonDocument.Parse(assetsJson);

        return document
            .RootElement
            .GetProperty("libraries")
            .EnumerateObject()
            .ToDictionary(
                static library => library.Name,
                static library => library
                        .Value
                        .GetProperty("type")
                        .GetString()
                    ?? string.Empty,
                StringComparer.Ordinal);
    }

    /// <summary>Lists every way a resolved graph deviates from what the consumer may contain.</summary>
    /// <param name="consumer">The consumer directory.</param>
    /// <param name="libraries">The kind of each resolved library, by <c>id/version</c>.</param>
    /// <param name="version">The packed version.</param>
    /// <returns>One entry per violation; empty when the graph is what the consumer may contain.</returns>
    internal static IReadOnlyList<string> FindViolations(
        string consumer,
        IReadOnlyDictionary<string, string> libraries,
        string version
    )
    {
        List<string> violations = [];
        var resolved = libraries
            .Keys
            .Select(static key => (Id: key[..key.IndexOf('/', StringComparison.Ordinal)],
                Version: key[(key.IndexOf('/', StringComparison.Ordinal) + 1)..]))
            .ToArray();

        // WHY: A project library means a project reference slipped in, and the consumer would prove nothing about
        // the packages.
        violations.AddRange(
            libraries
                .Where(static library => library.Value != "package")
                .Select(static library => "not a package: " + library.Key));

        var expected = PackageConsumerProfile.ExpectedPackages(consumer);
        var shipped = resolved
            .Where(static library => PackageConsumerProfile.PackageIds.Contains(library.Id, StringComparer.Ordinal))
            .ToArray();

        violations.AddRange(
            expected
                .Where(id => !shipped.Contains((id, version)))
                .Select(id => $"missing: {id}/{version}"));

        violations.AddRange(
            shipped
                .Where(library => !expected.Contains(library.Id, StringComparer.Ordinal) || library.Version != version)
                .Select(static library => $"foreign or other version: {library.Id}/{library.Version}"));

        // WHY: An adapter brings exactly its native provider; no undeclared adapter may hide a missing dependency
        // or make another provider's registration available.
        var expectedProviders = expected
            .Where(PackageConsumerProfile.NativeProviders.ContainsKey)
            .Select(id => PackageConsumerProfile.NativeProviders[id])
            .ToHashSet(StringComparer.Ordinal);

        violations.AddRange(
            PackageConsumerProfile
                .NativeProviders
                .Values
                .Where(provider
                    => resolved.Any(library => library.Id == provider) != expectedProviders.Contains(provider))
                .Select(static provider => "native provider present or missing against the contract: " + provider));

        // WHY: The core package is dependency-free; its consumer resolves nothing else.
        if (consumer == "Core"
            && resolved.Length != 1)
        {
            violations.Add("the core consumer resolved more than the core package");
        }

        return violations;
    }
}

namespace Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests;

/// <summary>Compares a packed primary and symbol package with what the package may contain and declare.</summary>
internal static class PackageContract
{
    private const string Framework = "net10.0";
    private const string Repository = "https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet";

    /// <summary>Lists every way the payload, the metadata or the symbols of a package deviate from the contract.</summary>
    /// <param name="packageId">The package ID.</param>
    /// <param name="staging">The staged packages and the reviewed versions.</param>
    /// <param name="license">The bytes of the repository's license file.</param>
    /// <returns>One entry per violation; empty when the package meets the contract.</returns>
    internal static IReadOnlyList<string> FindViolations(
        string packageId,
        PackedPackagesStaging staging,
        byte[] license
    )
    {
        List<string> violations = [];
        var primary = ReadEntries(Path.Combine(staging.Feed, $"{packageId}.{staging.Version}.nupkg"));
        var symbols = ReadEntries(Path.Combine(staging.Feed, $"{packageId}.{staging.Version}.snupkg"));
        var library = $"lib/{Framework}/{packageId}";

        violations.AddRange(
            LayoutViolations(
                primary,
                packageId,
                [
                    library + ".dll", library + ".xml", "LICENSE",
                    "README.md", "icon-128.png",
                ]));

        violations.AddRange(LayoutViolations(symbols, packageId, [library + ".pdb"]));

        if (primary.TryGetValue("LICENSE", out var packedLicense)
            && !packedLicense
                .AsSpan()
                .SequenceEqual(license))
        {
            violations.Add("LICENSE differs from the repository license");
        }

        if (primary.TryGetValue(library + ".xml", out var documentation)
            && Load(documentation)
                .Root
                ?.Element("assembly")
                ?.Element("name")
                ?.Value
            != packageId)
        {
            violations.Add("XML documentation names another assembly");
        }

        var metadata = Metadata(primary, packageId);
        violations.AddRange(MetadataViolations(metadata, packageId, staging.Version));

        if (Metadata(symbols, packageId)
            .Descendants()
            .All(static element => element.Name.LocalName != "packageType"
                || (string?)element.Attribute("name") != "SymbolsPackage"))
        {
            violations.Add("the symbol package does not declare SymbolsPackage");
        }

        violations.AddRange(DependencyViolations(metadata, packageId, staging));

        if (primary.TryGetValue(library + ".dll", out var assembly)
            && symbols.TryGetValue(library + ".pdb", out var pdb))
        {
            violations.AddRange(PortableSymbols.FindViolations(assembly, pdb, packageId));
        }

        return violations;
    }

    /// <summary>Parses XML bytes, including a byte order mark.</summary>
    private static XDocument Load(
        byte[] content
    )
    {
        using var stream = new MemoryStream(content, writable: false);

        return XDocument.Load(stream);
    }

    private static Dictionary<string, byte[]> ReadEntries(
        string path
    )
    {
        using var archive = ZipFile.OpenRead(path);

        return archive
            .Entries
            .Where(static entry => !entry.FullName.EndsWith('/'))
            .ToDictionary(
                static entry => entry.FullName,
                static entry =>
                {
                    using var stream = entry.Open();
                    using var buffer = new MemoryStream();
                    stream.CopyTo(buffer);

                    return buffer.ToArray();
                },
                StringComparer.Ordinal);
    }

    private static IEnumerable<string> LayoutViolations(
        Dictionary<string, byte[]> entries,
        string packageId,
        string[] payload
    )
    {
        // WHY: Only the declared payload and the ordinary NuGet container metadata may ship.
        foreach (var name in entries.Keys)
        {
            var container = name is "_rels/.rels" or "[Content_Types].xml"
                || name == packageId + ".nuspec"
                || (name.StartsWith("package/services/metadata/core-properties/", StringComparison.Ordinal)
                    && name.EndsWith(".psmdcp", StringComparison.Ordinal));

            if (!container
                && !payload.Contains(name, StringComparer.Ordinal))
            {
                yield return "unexpected package entry: " + name;
            }
        }

        foreach (var name in payload.Where(name => !entries.TryGetValue(name, out var content) || content.Length == 0))
        {
            yield return "missing or empty package entry: " + name;
        }
    }

    private static XElement Metadata(
        Dictionary<string, byte[]> entries,
        string packageId
    ) => Load(entries[packageId + ".nuspec"])
        .Root!
        .Elements()
        .Single(static element => element.Name.LocalName == "metadata");

    private static string? Value(
        XElement metadata,
        string name
    ) => metadata
        .Elements()
        .SingleOrDefault(element => element.Name.LocalName == name)
        ?.Value;

    private static IEnumerable<string> MetadataViolations(
        XElement metadata,
        string packageId,
        string version
    )
    {
        if (Value(metadata, "id") != packageId
            || Value(metadata, "version") != version)
        {
            yield return "the nuspec names another package identity";
        }

        var license = metadata
            .Elements()
            .SingleOrDefault(static element => element.Name.LocalName == "license");

        if (license is null
            || (string?)license.Attribute("type") != "expression"
            || license.Value != "MIT")
        {
            yield return "the package does not declare the MIT license expression";
        }

        if (Value(metadata, "readme") != "README.md")
        {
            yield return "the package does not declare README.md";
        }

        if (Value(metadata, "icon") != "icon-128.png")
        {
            yield return "the package does not declare its icon";
        }

        if (string.IsNullOrWhiteSpace(Value(metadata, "tags")))
        {
            yield return "the package declares no tags";
        }

        var repository = metadata
            .Elements()
            .SingleOrDefault(static element => element.Name.LocalName == "repository");

        if (repository is null
            || (string?)repository.Attribute("type") != "git"
            || (string?)repository.Attribute("url") != Repository)
        {
            yield return "the package does not declare the repository";
        }
    }

    private static IEnumerable<string> DependencyViolations(
        XElement metadata,
        string packageId,
        PackedPackagesStaging staging
    )
    {
        var groups = metadata
            .Descendants()
            .Where(static element => element.Name.LocalName == "group")
            .ToArray();

        if (groups is not [var group]
            || (string?)group.Attribute("targetFramework") != Framework)
        {
            yield return $"the package must declare exactly one {Framework} dependency group";

            yield break;
        }

        var declared = group
            .Elements()
            .ToDictionary(
                static element => (string)element.Attribute("id")!,
                static element
                    => ((string?)element.Attribute("version") ?? string.Empty).Replace(
                        " ",
                        "",
                        StringComparison.Ordinal),
                StringComparer.Ordinal);

        var expected = ExpectedDependencies(packageId, staging);

        foreach (var (id, range) in expected)
        {
            if (!declared.TryGetValue(id, out var actual))
            {
                yield return "missing dependency: " + id;
            }
            else if (actual != range)
            {
                yield return $"dependency {id} declares {actual} instead of {range}";
            }
        }

        foreach (var id in declared.Keys.Except(expected.Keys, StringComparer.Ordinal))
        {
            yield return "dependency outside the shipping contract: " + id;
        }
    }

    /// <summary>Gets the complete dependency closure each package must declare.</summary>
    /// <remarks>
    /// WHY: The core package stays dependency-free. The common EF package accepts newer core packages, but adapters
    /// use the common package's private ABI and must bind the exact version they were built with. Each adapter
    /// depends only on its own native provider, so no consumer receives a foreign provider. The SQL Server adapter
    /// also owns the minimum of the security package that SqlClient requests transitively.
    /// </remarks>
    private static Dictionary<string, string> ExpectedDependencies(
        string packageId,
        PackedPackagesStaging staging
    )
    {
        var version = staging.Version;
        var ranges = staging.Versions.Properties;

        var dependencies = packageId switch
        {
            PackageConsumerProfile.Core => [],
            PackageConsumerProfile.EntityFrameworkCore => new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [PackageConsumerProfile.Core] = version,
                ["Microsoft.EntityFrameworkCore"] = ranges["EfCorePackageVersion"],
                ["Microsoft.EntityFrameworkCore.Relational"] = ranges["EfCorePackageVersion"],
            },
            PackageConsumerProfile.MySql => Adapter(
                version,
                "Doka.EntityFrameworkCore.MySql",
                ranges["DokaMySqlPackageVersion"]),
            PackageConsumerProfile.Postgres => Adapter(
                version,
                "Npgsql.EntityFrameworkCore.PostgreSQL",
                ranges["NpgsqlPackageVersion"]),
            PackageConsumerProfile.Sqlite => Adapter(
                version,
                "Microsoft.EntityFrameworkCore.Sqlite",
                ranges["EfCorePackageVersion"]),
            PackageConsumerProfile.SqlServer => Adapter(
                version,
                "Microsoft.EntityFrameworkCore.SqlServer",
                ranges["EfCorePackageVersion"]),
            _ => throw new ArgumentOutOfRangeException(nameof(packageId), packageId, "Unknown package."),
        };

        if (packageId == PackageConsumerProfile.SqlServer)
        {
            dependencies["System.Security.Cryptography.Pkcs"] =
                staging.Versions.Packages["System.Security.Cryptography.Pkcs"];
        }

        return dependencies;
    }

    private static Dictionary<string, string> Adapter(
        string version,
        string provider,
        string range
    ) => new(StringComparer.Ordinal)
    {
        [PackageConsumerProfile.EntityFrameworkCore] = $"[{version}]",
        [provider] = range.Replace(" ", "", StringComparison.Ordinal),
    };
}

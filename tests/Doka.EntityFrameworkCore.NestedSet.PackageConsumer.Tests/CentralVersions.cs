namespace Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests;

/// <summary>Holds the reviewed versions and dependency ranges of <c>Directory.Packages.props</c>.</summary>
/// <param name="Properties">The version properties, such as the shipping dependency ranges, by name.</param>
/// <param name="Packages">The central version of each package, with properties replaced by their values.</param>
internal sealed record CentralVersions(
    IReadOnlyDictionary<string, string> Properties,
    IReadOnlyDictionary<string, string> Packages
)
{
    /// <summary>Reads the version properties and package versions of the file.</summary>
    /// <param name="path">The path of <c>Directory.Packages.props</c>.</param>
    /// <returns>The reviewed versions.</returns>
    internal static CentralVersions Read(
        string path
    )
    {
        var document = XDocument.Load(path);
        var properties = document
            .Descendants("PropertyGroup")
            .Elements()
            .Where(static element => element.Name.LocalName.EndsWith("PackageVersion", StringComparison.Ordinal))
            .ToDictionary(
                static element => element.Name.LocalName,
                static element => element.Value.Trim(),
                StringComparer.Ordinal);

        var packages = document
            .Descendants("PackageVersion")
            .ToDictionary(
                static element => (string)element.Attribute("Include")!,
                element => Expand((string)element.Attribute("Version")!, properties),
                StringComparer.Ordinal);

        return new CentralVersions(properties, packages);
    }

    private static string Expand(
        string value,
        Dictionary<string, string> properties
    ) => value.StartsWith("$(", StringComparison.Ordinal) && value.EndsWith(')')
        ? properties[value[2..^1]]
        : value;
}

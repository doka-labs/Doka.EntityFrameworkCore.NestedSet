// WHY: This linked source compiles in projects with different global imports, so the type alias stays local.

// WHY: The test library, the samples, the benchmarks and a package consumer link this file, and each uses a different
// subset of its members; a member unused or only used inside this file in one project is used by another.
// ReSharper disable UnusedMember.Global, MemberCanBePrivate.Global

using MySqlServerVersion = Doka.EntityFrameworkCore.MySql.MySqlServerVersion;

// WHY: The samples link this file next to the test library and grant it their internals; a separate namespace keeps
// the two copies from colliding in test assemblies that see both.
#if NESTEDSET_SAMPLE
namespace Doka.EntityFrameworkCore.NestedSet.Samples;
#else
namespace Doka.EntityFrameworkCore.NestedSet.Testing;
#endif

/// <summary>Selects the database images of a test run from the embedded <c>docker/compose.yml</c>.</summary>
/// <remarks>
/// A run tests one target per provider. Without environment variables the MySQL provider tests MariaDB 12.3
/// (<c>mariadb123</c>), PostgreSQL tests <c>postgres17</c> and SQL Server tests <c>sqlserver2022</c>.
/// </remarks>
internal static class DatabaseTestTargets
{
    /// <summary>Identifies the embedded copy of <c>docker/compose.yml</c> in the consuming assembly.</summary>
    private const string ResourceName = "Doka.NestedSet.DatabaseImages";

    /// <summary>Identifies the Doka provider shared by MySQL and MariaDB test configurations.</summary>
    internal const string MySqlProviderName = "Doka.EntityFrameworkCore.MySql";

    /// <summary>Selects <c>mysql</c> or <c>mariadb</c> for the MySQL provider tests.</summary>
    private const string MySqlEngineVariable = "NESTEDSET_MYSQL_ENGINE";

    /// <summary>Selects the version tag of the MySQL or MariaDB image from <c>docker/compose.yml</c>.</summary>
    private const string MySqlVersionVariable = "NESTEDSET_MYSQL_VERSION";

    /// <summary>Overrides the MySQL or MariaDB image with an explicit reference.</summary>
    private const string MySqlImageVariable = "NESTEDSET_MYSQL_IMAGE";

    /// <summary>Selects the version tag of the PostgreSQL image from <c>docker/compose.yml</c>.</summary>
    private const string PostgreSqlVersionVariable = "NESTEDSET_POSTGRES_VERSION";

    /// <summary>Overrides the PostgreSQL image with an explicit reference.</summary>
    private const string PostgreSqlImageVariable = "NESTEDSET_POSTGRES_IMAGE";

    /// <summary>Overrides the SQL Server image with an explicit reference.</summary>
    private const string SqlServerImageVariable = "NESTEDSET_SQLSERVER_IMAGE";

    /// <summary>The default target of the MySQL provider tests.</summary>
    private const string DefaultMariaDbTarget = "mariadb123";

    /// <summary>The MySQL line used when the MySQL engine is selected without a version.</summary>
    private const string DefaultMySqlTarget = "mysql84";

    /// <summary>The default PostgreSQL target.</summary>
    private const string DefaultPostgreSqlTarget = "postgres17";

    /// <summary>The default SQL Server target.</summary>
    private const string DefaultSqlServerTarget = "sqlserver2022";

    private static readonly Dictionary<string, string> s_images = LoadImages();

    /// <summary>Gets the engine of the MySQL provider tests: <c>MySql</c> or <c>MariaDb</c>.</summary>
    internal static string SelectedMySqlEngine { get; } = ReadMySqlEngine(
        Environment.GetEnvironmentVariable(MySqlEngineVariable));

    /// <summary>Gets the MariaDB image shared by runtime, migration, and benchmark fixtures.</summary>
    internal static string MariaDbImage { get; } = SelectedMySqlEngine == "MariaDb"
        ? Resolve(
            "mariadb",
            DefaultMariaDbTarget,
            Environment.GetEnvironmentVariable(MySqlVersionVariable),
            Environment.GetEnvironmentVariable(MySqlImageVariable))
        : GetImage(DefaultMariaDbTarget);

    /// <summary>Gets the MySQL image shared by runtime, migration, and benchmark fixtures.</summary>
    internal static string MySqlImage { get; } = SelectedMySqlEngine == "MySql"
        ? Resolve(
            "mysql",
            DefaultMySqlTarget,
            Environment.GetEnvironmentVariable(MySqlVersionVariable),
            Environment.GetEnvironmentVariable(MySqlImageVariable))
        : GetImage(DefaultMySqlTarget);

    /// <summary>Gets the PostgreSQL image shared by runtime, migration, and benchmark fixtures.</summary>
    internal static string PostgreSqlImage { get; } = Resolve(
        "postgres",
        DefaultPostgreSqlTarget,
        Environment.GetEnvironmentVariable(PostgreSqlVersionVariable),
        Environment.GetEnvironmentVariable(PostgreSqlImageVariable));

    /// <summary>Gets the SQL Server image for the supported Linux x64 host.</summary>
    internal static string SqlServerImage { get; } = Resolve(
        "mcr.microsoft.com/mssql/server",
        DefaultSqlServerTarget,
        configuredVersion: null,
        Environment.GetEnvironmentVariable(SqlServerImageVariable));

    /// <summary>Gets the MariaDB capability profile derived from the image's version tag.</summary>
    internal static MySqlServerVersion MariaDb { get; } = MySqlServerVersion.MariaDb(ImageVersion(MariaDbImage));

    /// <summary>Gets the MySQL capability profile derived from the image's version tag.</summary>
    internal static MySqlServerVersion MySql { get; } = MySqlServerVersion.MySql(ImageVersion(MySqlImage));

    /// <summary>Gets the PostgreSQL version the provider must assume, derived from the image's version tag.</summary>
    /// <remarks>Npgsql 11 assumes PostgreSQL 16 unless the application names the version of an older server.</remarks>
    internal static Version PostgreSql { get; } = new(TagMajor(PostgreSqlImage), 0);

    /// <summary>Gets the compatibility level of the SQL Server image: 150 for 2019, 160 for 2022, 170 for 2025.</summary>
    /// <remarks>EF Core 11 assumes level 160 unless the application names the level of an older server.</remarks>
    internal static int SqlServerCompatibilityLevel { get; } = CompatibilityLevel(SqlServerImage);

    /// <summary>Gets the pinned image of one service of <c>docker/compose.yml</c>.</summary>
    /// <param name="target">The service name, which is the test target.</param>
    /// <returns>The tagged, digest-pinned image reference.</returns>
    /// <exception cref="InvalidOperationException">The file declares no such service.</exception>
    internal static string GetImage(
        string target
    ) => s_images.TryGetValue(target, out var image)
        ? image
        : throw new InvalidOperationException($"docker/compose.yml declares no database target '{target}'.");

    /// <summary>Maps the engine variable to the engine name of the provider tests.</summary>
    /// <param name="value">The variable value, or null when it is not set.</param>
    /// <returns><c>MariaDb</c> by default, otherwise the selected engine.</returns>
    /// <exception cref="InvalidOperationException">The value names another engine.</exception>
    internal static string ReadMySqlEngine(
        string? value
    ) => string.IsNullOrWhiteSpace(value)
        ? "MariaDb"
        : value.Trim() switch
        {
            "mariadb" => "MariaDb",
            "mysql" => "MySql",
            _ => throw new InvalidOperationException($"{MySqlEngineVariable} must be mysql or mariadb."),
        };

    /// <summary>
    /// Selects an image: an explicit reference, the pinned image of a version, or the default target.
    /// </summary>
    /// <param name="repository">The image repository of the engine.</param>
    /// <param name="defaultTarget">The service used when nothing is selected.</param>
    /// <param name="configuredVersion">The selected version tag, or null.</param>
    /// <param name="configuredImage">The explicit image reference, or null.</param>
    /// <returns>The image reference to start.</returns>
    /// <exception cref="InvalidOperationException">The selected version has no pinned service.</exception>
    internal static string Resolve(
        string repository,
        string defaultTarget,
        string? configuredVersion,
        string? configuredImage
    )
    {
        if (!string.IsNullOrWhiteSpace(configuredImage))
        {
            return configuredImage.Trim();
        }

        if (string.IsNullOrWhiteSpace(configuredVersion))
        {
            return GetImage(defaultTarget);
        }

        var tagged = repository + ":" + configuredVersion.Trim() + "@";

        // WHY: A selected version must resolve to a reviewed pin; an unpinned tag could change between runs.
        return s_images.Values.FirstOrDefault(image => image.StartsWith(tagged, StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"docker/compose.yml pins no image '{tagged[..^1]}'.");
    }

    /// <summary>Reads the image of every service of a Compose file as data.</summary>
    /// <param name="reader">The text of <c>docker/compose.yml</c>.</param>
    /// <returns>The image reference of each service, by service name.</returns>
    /// <exception cref="InvalidOperationException">
    /// A service has no image, more than one image, a build section, an invalid name, or an image reference that
    /// is not a tagged SHA-256 pin; or the file declares no service.
    /// </exception>
    internal static Dictionary<string, string> Parse(
        TextReader reader
    )
    {
        ArgumentNullException.ThrowIfNull(reader);

        const string invalid =
            "docker/compose.yml requires uniquely named services that each pin exactly one tagged SHA-256 image.";

        Dictionary<string, string> images = new(StringComparer.Ordinal);
        var inServices = false;
        string? service = null;

        while (reader.ReadLine() is { } line)
        {
            var entry = line.Trim();

            if (entry.Length == 0
                || entry.StartsWith('#'))
            {
                continue;
            }

            if (line[0] != ' ')
            {
                RequireImage(service, images, invalid);
                service = null;
                inServices = entry == "services:";

                continue;
            }

            if (!inServices)
            {
                continue;
            }

            if (line.StartsWith("  ", StringComparison.Ordinal)
                && line[2] != ' ')
            {
                RequireImage(service, images, invalid);
                service = entry.EndsWith(':')
                    ? entry[..^1]
                    : throw new InvalidOperationException(invalid);

                if (!IsTarget(service)
                    || images.ContainsKey(service))
                {
                    throw new InvalidOperationException(invalid);
                }

                continue;
            }

            // WHY: Only keys of the service itself count; the same words deeper in a service are its own data.
            if (!line.StartsWith("    ", StringComparison.Ordinal)
                || line[4] == ' ')
            {
                continue;
            }

            if (entry.StartsWith("build:", StringComparison.Ordinal))
            {
                throw new InvalidOperationException(invalid);
            }

            if (!entry.StartsWith("image:", StringComparison.Ordinal))
            {
                continue;
            }

            var image = entry["image:".Length..]
                .Trim();

            if (service is null
                || !HasPinnedTag(image)
                || !images.TryAdd(service, image))
            {
                throw new InvalidOperationException(invalid);
            }
        }

        RequireImage(service, images, invalid);

        return images.Count == 0
            ? throw new InvalidOperationException("docker/compose.yml must pin the image of at least one service.")
            : images;
    }

    /// <summary>Derives Doka's capability version from the same tag that selects the running server.</summary>
    /// <param name="image">An image with a version tag, optionally followed by a digest.</param>
    /// <returns>The server version used for SQL capability selection.</returns>
    internal static Version ImageVersion(
        string image
    )
    {
        var digestStart = image.IndexOf('@', StringComparison.Ordinal);
        var end = digestStart < 0
            ? image.Length
            : digestStart;

        // WHY: A registry port contains an earlier colon; the final colon before the digest identifies the version tag.
        var tagStart = image
                .AsSpan(0, end)
                .LastIndexOf(':')
            + 1;

        return Version.Parse(image.AsSpan(tagStart, end - tagStart));
    }

    /// <summary>Maps a SQL Server image to the highest compatibility level of its release.</summary>
    /// <param name="image">A SQL Server image whose tag starts with the release year.</param>
    /// <returns>150 for 2019, 160 for 2022 and 170 for 2025.</returns>
    /// <exception cref="InvalidOperationException">The tag names another release.</exception>
    internal static int CompatibilityLevel(
        string image
    ) => TagMajor(image) switch
    {
        2019 => 150,
        2022 => 160,
        2025 => 170,
        var release =>
            throw new InvalidOperationException($"No compatibility level is known for SQL Server {release}."),
    };

    /// <summary>Reads the leading number of an image's tag, such as 15 of <c>15.20-alpine3.25</c>.</summary>
    /// <param name="image">An image with a tag that starts with a number, optionally followed by a digest.</param>
    /// <returns>The leading number of the tag.</returns>
    /// <exception cref="InvalidOperationException">The tag does not start with a number.</exception>
    internal static int TagMajor(
        string image
    )
    {
        var digestStart = image.IndexOf('@', StringComparison.Ordinal);
        var tag = image.AsSpan(
            0,
            digestStart < 0
                ? image.Length
                : digestStart);

        tag = tag[(tag.LastIndexOf(':') + 1)..];
        var major = 0;
        var digits = 0;

        // WHY: The digits are read directly, so this linked file needs no culture import in any project.
        while (digits < tag.Length
            && char.IsAsciiDigit(tag[digits]))
        {
            major = checked(major * 10 + (tag[digits] - '0'));
            digits++;
        }

        return digits > 0
            ? major
            : throw new InvalidOperationException($"The image tag of '{image}' does not start with a number.");
    }

    /// <summary>Reads the embedded file once, preserving one owner for automated image updates.</summary>
    /// <returns>Image references keyed by their service names.</returns>
    private static Dictionary<string, string> LoadImages()
    {
        using var stream = typeof(DatabaseTestTargets).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("The consuming assembly does not embed docker/compose.yml.");

        using var reader = new StreamReader(stream);

        return Parse(reader);
    }

    /// <summary>Rejects a service that ended without its image.</summary>
    private static void RequireImage(
        string? service,
        Dictionary<string, string> images,
        string message
    )
    {
        if (service is not null
            && !images.ContainsKey(service))
        {
            throw new InvalidOperationException(message);
        }
    }

    /// <summary>Recognizes only lowercase alphanumeric service names, which are the test targets.</summary>
    private static bool IsTarget(
        string value
    ) => value.Length > 0
        && value[0] is >= 'a' and <= 'z'
        && value.All(static character => character is >= 'a' and <= 'z' or >= '0' and <= '9');

    /// <summary>
    /// Requires a version tag and an entire lowercase SHA-256 digest, including for registry-port references.
    /// </summary>
    /// <param name="image">The image reference of a service.</param>
    /// <returns>Whether the reference has the immutable shape required by the container fixtures.</returns>
    private static bool HasPinnedTag(
        string image
    )
    {
        const string digestMarker = "@sha256:";
        var digestStart = image.IndexOf(digestMarker, StringComparison.Ordinal);
        if (digestStart < 0
            || image.Length - digestStart != digestMarker.Length + 64)
        {
            return false;
        }

        var reference = image.AsSpan(0, digestStart);
        var tagStart = reference.LastIndexOf(':');
        if (tagStart <= reference.LastIndexOf('/')
            || tagStart == reference.Length - 1
            || reference.Contains('@')
            || reference.Contains(' '))
        {
            return false;
        }

        foreach (var character in image.AsSpan(digestStart + digestMarker.Length))
        {
            if (character is not (>= '0' and <= '9' or >= 'a' and <= 'f'))
            {
                return false;
            }
        }

        return true;
    }
}

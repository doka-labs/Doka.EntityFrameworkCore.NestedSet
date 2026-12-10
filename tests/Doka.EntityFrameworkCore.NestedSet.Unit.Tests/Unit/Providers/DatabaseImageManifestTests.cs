namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Guards the embedded image pins and the target selection before a fixture acquires a server.</summary>
public sealed class DatabaseImageManifestTests
{
    /// <summary>Every supported target is a service of docker/compose.yml with a tagged index digest.</summary>
    /// <param name="target">The service name, which is the test target.</param>
    /// <param name="repository">The image repository and version prefix of the target's engine line.</param>
    [Theory]
    [InlineData("mysql84", "mysql:8.4.")]
    [InlineData("mysql97", "mysql:9.7.")]
    [InlineData("mariadb1011", "mariadb:10.11.")]
    [InlineData("mariadb114", "mariadb:11.4.")]
    [InlineData("mariadb118", "mariadb:11.8.")]
    [InlineData("mariadb123", "mariadb:12.3.")]
    [InlineData("postgres15", "postgres:15.")]
    [InlineData("postgres16", "postgres:16.")]
    [InlineData("postgres17", "postgres:17.")]
    [InlineData("postgres18", "postgres:18.")]
    [InlineData("postgres19", "postgres:19.")]
    [InlineData("sqlserver2019", "mcr.microsoft.com/mssql/server:2019-")]
    [InlineData("sqlserver2022", "mcr.microsoft.com/mssql/server:2022-")]
    [InlineData("sqlserver2025", "mcr.microsoft.com/mssql/server:2025-")]
    public void GetImage_DeclaredTarget_ResolvesTaggedDigest(
        string target,
        string repository
    )
    {
        // Arrange
        const string marker = "@sha256:";

        // Act
        var image = DatabaseTestTargets.GetImage(target);

        // Assert
        Assert.StartsWith(repository, image, StringComparison.Ordinal);
        var digest = image[(image.IndexOf(marker, StringComparison.Ordinal) + marker.Length)..];
        Assert.Equal(64, digest.Length);
        Assert.All(digest, static character => Assert.True(character is >= '0' and <= '9' or >= 'a' and <= 'f'));
    }

    /// <summary>An undeclared target cannot silently select a mutable or unrelated image.</summary>
    [Fact]
    public void GetImage_UnknownTarget_IsRejected()
    {
        // Arrange
        const string target = "missing";

        // Act
        var error = Record.Exception(() => DatabaseTestTargets.GetImage(target));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }

    /// <summary>Without an engine selection the MySQL provider tests the default MariaDB target.</summary>
    /// <param name="value">An absent or blank engine selection.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void ReadMySqlEngine_NoSelection_SelectsMariaDb(
        string? value
    )
    {
        // Arrange
        const string expected = "MariaDb";

        // Act
        var engine = DatabaseTestTargets.ReadMySqlEngine(value);

        // Assert
        Assert.Equal(expected, engine);
    }

    /// <summary>The two engine values select their engine.</summary>
    /// <param name="value">The engine variable value.</param>
    /// <param name="expected">The selected engine.</param>
    [Theory]
    [InlineData("mariadb", "MariaDb")]
    [InlineData("mysql", "MySql")]
    public void ReadMySqlEngine_KnownValue_SelectsEngine(
        string value,
        string expected
    )
    {
        // Arrange
        var selection = value;

        // Act
        var engine = DatabaseTestTargets.ReadMySqlEngine(selection);

        // Assert
        Assert.Equal(expected, engine);
    }

    /// <summary>Any other engine value fails before a server starts.</summary>
    /// <param name="value">The rejected engine variable value.</param>
    [Theory]
    [InlineData("MySql")]
    [InlineData("postgres")]
    public void ReadMySqlEngine_UnknownValue_IsRejected(
        string value
    )
    {
        // Arrange
        var selection = value;

        // Act
        var error = Record.Exception(() => DatabaseTestTargets.ReadMySqlEngine(selection));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }

    /// <summary>An explicit image wins, a version resolves to its pin, and nothing selects the default target.</summary>
    [Fact]
    public void Resolve_Selection_PrefersImageThenVersionThenDefault()
    {
        // Arrange
        var pinned = DatabaseTestTargets.GetImage("mariadb118");
        var tag = pinned[..pinned.IndexOf('@', StringComparison.Ordinal)];
        var version = tag[(tag.IndexOf(':', StringComparison.Ordinal) + 1)..];

        // Act
        var explicitImage = DatabaseTestTargets.Resolve(
            "mariadb",
            "mariadb123",
            version,
            " private.example/mariadb:1.2.3 ");

        var byVersion = DatabaseTestTargets.Resolve("mariadb", "mariadb123", version, null);
        var byDefault = DatabaseTestTargets.Resolve("mariadb", "mariadb123", null, " ");

        // Assert
        Assert.Equal("private.example/mariadb:1.2.3", explicitImage);
        Assert.Equal(pinned, byVersion);
        Assert.Equal(DatabaseTestTargets.GetImage("mariadb123"), byDefault);
    }

    /// <summary>A version without a reviewed pin fails instead of starting an unpinned tag.</summary>
    [Fact]
    public void Resolve_UnpinnedVersion_IsRejected()
    {
        // Arrange
        const string version = "99.0.1";

        // Act
        var error = Record.Exception(() => DatabaseTestTargets.Resolve("postgres", "postgres17", version, null));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }

    /// <summary>Doka's capability version always follows the tag selected by the actual image.</summary>
    /// <param name="mariaDb">Whether to check the MariaDB or MySQL capability profile.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Version_CapabilityVersion_MatchesImageTag(
        bool mariaDb
    )
    {
        // Arrange
        var image = mariaDb
            ? DatabaseTestTargets.MariaDbImage
            : DatabaseTestTargets.MySqlImage;

        var version = mariaDb
            ? DatabaseTestTargets.MariaDb
            : DatabaseTestTargets.MySql;

        var tag = image
            .Split(':', '@')[1];

        // Act
        var actual = version.Version.ToString();

        // Assert
        Assert.Equal(tag, actual);
        Assert.Equal(mariaDb, version.IsMariaDb);
    }

    /// <summary>A registry port does not substitute for the image's required version tag.</summary>
    [Fact]
    public void ImageVersion_RegistryPortWithVersionTag_ReadsTheTag()
    {
        // Arrange
        var reference = $"registry.example:5000/mysql:8.4.11@sha256:{new string('a', 64)}";

        // Act
        var version = DatabaseTestTargets.ImageVersion(reference);

        // Assert
        Assert.Equal(new Version(8, 4, 11), version);
    }

    /// <summary>A PostgreSQL tag with a patch and a distribution suffix yields the major version.</summary>
    [Fact]
    public void TagMajor_PostgreSqlDistributionTag_ReadsTheMajorVersion()
    {
        // Arrange
        var reference = $"postgres:15.20-alpine3.25@sha256:{new string('a', 64)}";

        // Act
        var major = DatabaseTestTargets.TagMajor(reference);

        // Assert
        Assert.Equal(15, major);
    }

    /// <summary>A tag without a leading number is rejected instead of yielding a version of zero.</summary>
    [Fact]
    public void TagMajor_TagWithoutLeadingNumber_IsRejected()
    {
        // Arrange
        var reference = $"postgres:latest@sha256:{new string('a', 64)}";

        // Act
        var error = Record.Exception(() => DatabaseTestTargets.TagMajor(reference));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }

    /// <summary>Every pinned SQL Server release maps to the highest compatibility level it supports.</summary>
    /// <param name="tag">The version tag of the SQL Server image.</param>
    /// <param name="expected">The compatibility level of that release.</param>
    [Theory]
    [InlineData("2019-CU32-GDR14-ubuntu-20.04", 150)]
    [InlineData("2022-CU28-GDR1-ubuntu-22.04", 160)]
    [InlineData("2025-CU11-GDR1-ubuntu-24.04", 170)]
    public void CompatibilityLevel_PinnedSqlServerRelease_MapsToItsLevel(
        string tag,
        int expected
    )
    {
        // Arrange
        var reference = $"mcr.microsoft.com/mssql/server:{tag}@sha256:{new string('a', 64)}";

        // Act
        var level = DatabaseTestTargets.CompatibilityLevel(reference);

        // Assert
        Assert.Equal(expected, level);
    }

    /// <summary>An unknown SQL Server release is rejected instead of silently assuming a level.</summary>
    [Fact]
    public void CompatibilityLevel_UnknownSqlServerRelease_IsRejected()
    {
        // Arrange
        var reference = $"mcr.microsoft.com/mssql/server:2017-latest@sha256:{new string('a', 64)}";

        // Act
        var error = Record.Exception(() => DatabaseTestTargets.CompatibilityLevel(reference));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }

    /// <summary>Comments, line endings, other keys and other sections do not create targets or change an image.</summary>
    [Fact]
    public void Parse_CommentsOtherKeysAndOtherSections_PreserveOnlyDeclaredTargets()
    {
        // Arrange
        var image = "mysql:8.4.13@sha256:" + new string('a', 64);
        using var reader = new StringReader(
            "name: product\r\n\r\n# services:\r\n#   hidden:\r\n#     image: hidden\r\n"
            + "services:\r\n  mysql84:\r\n    # image: commented\r\n"
            + $"    image: {image}\r\n    environment:\r\n      image: \"a value named image\"\r\n"
            + "volumes:\r\n  mysql84-data:\r\n");

        // Act
        var images = DatabaseTestTargets.Parse(reader);

        // Assert
        var entry = Assert.Single(images);
        Assert.Equal("mysql84", entry.Key);
        Assert.Equal(image, entry.Value);
    }

    /// <summary>Every malformed service invalidates the file even after a valid service.</summary>
    /// <param name="fault">The independently rejected defect.</param>
    [Theory]
    [InlineData("NoImage")]
    [InlineData("NoDigest")]
    [InlineData("NoVersionTag")]
    [InlineData("EmptyTag")]
    [InlineData("UppercaseDigest")]
    [InlineData("ShortDigest")]
    [InlineData("InvalidName")]
    [InlineData("TrailingComment")]
    [InlineData("TwoImages")]
    [InlineData("Build")]
    [InlineData("NoColon")]
    public void Parse_InvalidService_CannotHideBehindValidService(
        string fault
    )
    {
        // Arrange
        var digest = new string('a', 64);
        var invalid = fault switch
        {
            "NoImage" => "  mysql97:\n    command: [--verbose]\n",
            "NoDigest" => "  mysql97:\n    image: mysql:9.7.4\n",
            "NoVersionTag" => $"  mysql97:\n    image: mysql@sha256:{digest}\n",
            "EmptyTag" => $"  mysql97:\n    image: mysql:@sha256:{digest}\n",
            "UppercaseDigest" => $"  mysql97:\n    image: mysql:9.7.4@sha256:{new string('A', 64)}\n",
            "ShortDigest" => $"  mysql97:\n    image: mysql:9.7.4@sha256:{digest[..63]}\n",
            "InvalidName" => $"  invalid_name:\n    image: mysql:9.7.4@sha256:{digest}\n",
            "TrailingComment" => $"  mysql97:\n    image: mysql:9.7.4@sha256:{digest} # note\n",
            "TwoImages" =>
                $"  mysql97:\n    image: mysql:9.7.4@sha256:{digest}\n    image: mysql:9.7.4@sha256:{digest}\n",
            "Build" => $"  mysql97:\n    build:\n      target: mysql97\n    image: mysql:9.7.4@sha256:{digest}\n",
            _ => "  mysql97\n",
        };

        var valid = "services:\n  mysql84:\n    image: mysql:8.4.13@sha256:" + new string('b', 64) + "\n";
        using var reader = new StringReader(valid + invalid);

        // Act
        // WHY: Record.Exception invokes its synchronous callback before returning; the reader remains owned here.
        // ReSharper disable once AccessToDisposedClosure
        var error = Record.Exception(() => DatabaseTestTargets.Parse(reader));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }

    /// <summary>A service name that occurs twice is rejected even when both pin the same image.</summary>
    [Fact]
    public void Parse_DuplicateService_IsRejected()
    {
        // Arrange
        var service = "  mysql84:\n    image: mysql:8.4.13@sha256:" + new string('a', 64) + "\n";
        using var reader = new StringReader("services:\n" + service + service);

        // Act
        // WHY: Record.Exception finishes the parser callback before this method disposes its reader.
        // ReSharper disable once AccessToDisposedClosure
        var error = Record.Exception(() => DatabaseTestTargets.Parse(reader));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }

    /// <summary>A file without a pinned service cannot establish an image inventory.</summary>
    /// <param name="file">The candidate file without a service.</param>
    [Theory]
    [InlineData("")]
    [InlineData("# No services\n\n")]
    [InlineData("services:\n")]
    [InlineData("volumes:\n  mysql84-data:\n")]
    public void Parse_FileWithoutService_IsRejected(
        string file
    )
    {
        // Arrange
        using var reader = new StringReader(file);

        // Act
        // WHY: The synchronous parser callback cannot survive Record.Exception or reach the reader after disposal.
        // ReSharper disable once AccessToDisposedClosure
        var error = Record.Exception(() => DatabaseTestTargets.Parse(reader));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
    }

    /// <summary>A null reader receives a direct argument error rather than a later resource failure.</summary>
    [Fact]
    public void Parse_NullReader_IsRejected()
    {
        // Arrange
        TextReader? reader = null;

        // Act
        var error = Record.Exception(() => DatabaseTestTargets.Parse(reader!));

        // Assert
        Assert.IsType<ArgumentNullException>(error);
    }
}

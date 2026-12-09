namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Guards the entire assembly fixture set independently of resource initialization and discovery.</summary>
public sealed class ProviderAssemblyFixtureContractTests
{
    /// <summary>Every executable registers exactly the server fixture and its owned migration fixtures.</summary>
    /// <param name="project">The provider test project whose registrations are checked.</param>
    [Theory]
    [InlineData("MySql")]
    [InlineData("PostgreSql")]
    [InlineData("SqlServer")]
    [InlineData("Sqlite")]
    public void FindErrors_OwnedAssembly_RegistersExactlyItsEngineFixtures(
        string project
    )
    {
        // Arrange
        var registrations = ExpectedRegistrations(project);
        var assemblyName = AssemblyName(project);

        // Act
        var errors = ProviderAssemblyFixtureContract.FindErrors(registrations, assemblyName);

        // Assert
        Assert.Empty(errors);
    }

    /// <summary>
    /// Bare, foreign, wrong-resource, and unrelated registrations cannot hide behind a filtered subset.
    /// </summary>
    /// <param name="unexpected">The additional registration that the executable does not own.</param>
    [Theory]
    [InlineData(typeof(ModelCompatibilityDatabase))]
    [InlineData(typeof(ProviderFixture<MigrationFixture, SqlServerEngine>))]
    [InlineData(typeof(ProviderFixture<ModelCompatibilityDatabase, SqliteEngine>))]
    [InlineData(typeof(ProviderFixture<MigrationFixture, PostgreSqlEngine>))]
    [InlineData(typeof(ProviderFixture<ProviderResources, SqliteEngine>))]
    [InlineData(typeof(UnrelatedFixture))]
    public void FindErrors_UnexpectedAssemblyFixture_IsRejected(
        Type unexpected
    )
    {
        // Arrange
        Type[] registrations = [.. ExpectedRegistrations("Sqlite"), unexpected];
        var assemblyName = AssemblyName("Sqlite");

        // Act
        var errors = ProviderAssemblyFixtureContract.FindErrors(registrations, assemblyName);

        // Assert
        var error = Assert.Single(errors);
        Assert.Contains("unexpected assembly fixture", error, StringComparison.Ordinal);
        Assert.Contains(unexpected.ToString(), error, StringComparison.Ordinal);
    }

    /// <summary>No registration of the shared MySQL and MariaDB executable may disappear.</summary>
    /// <param name="omitted">The index of the expected registration that is left out.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void FindErrors_MissingMySqlFamilyFixture_IsRejected(
        int omitted
    )
    {
        // Arrange
        var expected = ExpectedRegistrations("MySql");
        var registrations = expected
            .Where((_, index) => index != omitted)
            .ToArray();

        var assemblyName = AssemblyName("MySql");

        // Act
        var errors = ProviderAssemblyFixtureContract.FindErrors(registrations, assemblyName);

        // Assert
        var error = Assert.Single(errors);
        Assert.Contains("missing assembly fixture", error, StringComparison.Ordinal);
        Assert.Contains(
            expected[omitted]
                .ToString(),
            error,
            StringComparison.Ordinal);
    }

    /// <summary>An empty registration set reports every missing fixture rather than vacuously passing.</summary>
    /// <param name="project">The provider test project whose registrations are checked.</param>
    /// <param name="expectedCount">The number of registrations the project requires.</param>
    [Theory]
    [InlineData("MySql", 3)]
    [InlineData("PostgreSql", 2)]
    [InlineData("SqlServer", 2)]
    [InlineData("Sqlite", 2)]
    public void FindErrors_EmptyRegistrations_RejectsEveryExpectedFixture(
        string project,
        int expectedCount
    )
    {
        // Arrange
        var assemblyName = AssemblyName(project);

        // Act
        var errors = ProviderAssemblyFixtureContract.FindErrors([], assemblyName);

        // Assert
        Assert.Equal(expectedCount, errors.Count);
        Assert.All(errors, error => Assert.Contains("missing assembly fixture", error, StringComparison.Ordinal));
    }

    /// <summary>A missing registration set is rejected before any registration is inspected.</summary>
    [Fact]
    public void FindErrors_NullRegistrations_IsRejected()
    {
        // Arrange
        var assemblyName = AssemblyName("Sqlite");

        // Act
        var error = Record.Exception(() => ProviderAssemblyFixtureContract.FindErrors(null!, assemblyName));

        // Assert
        Assert.IsType<ArgumentNullException>(error);
    }

    /// <summary>An unregistered executable cannot select a permissive empty fixture contract.</summary>
    [Fact]
    public void FindErrors_UnknownAssembly_IsRejected()
    {
        // Arrange
        Type[] registrations = [typeof(TestDatabaseServers)];

        // Act
        var error = Record.Exception(() => ProviderAssemblyFixtureContract.FindErrors(registrations, "Unknown.Tests"));

        // Assert
        Assert.IsType<InvalidOperationException>(error);
        Assert.Contains("Unknown.Tests", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Provides an independent expected registration set instead of reusing the guard's catalog.</summary>
    private static Type[] ExpectedRegistrations(
        string project
    ) => project switch
    {
        "MySql" =>
        [
            typeof(TestDatabaseServers),
            typeof(ProviderFixture<MigrationFixture, MySqlEngine>),
            typeof(ProviderFixture<MigrationFixture, MariaDbEngine>),
        ],
        "PostgreSql" =>
        [
            typeof(TestDatabaseServers),
            typeof(ProviderFixture<MigrationFixture, PostgreSqlEngine>),
        ],
        "SqlServer" =>
        [
            typeof(TestDatabaseServers),
            typeof(ProviderFixture<MigrationFixture, SqlServerEngine>),
        ],
        "Sqlite" =>
        [
            typeof(TestDatabaseServers),
            typeof(ProviderFixture<MigrationFixture, SqliteEngine>),
        ],
        _ => throw new InvalidOperationException($"Unknown assembly registration probe '{project}'."),
    };

    /// <summary>Gets the executable identity expected by the metadata-only ownership guard.</summary>
    private static string AssemblyName(
        string project
    ) => $"Doka.EntityFrameworkCore.NestedSet.{project}.Tests";

    /// <summary>Represents a fixture type that no provider executable owns.</summary>
    private sealed class UnrelatedFixture;
}

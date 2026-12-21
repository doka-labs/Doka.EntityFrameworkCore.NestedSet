// WHY: The samples link this file next to the test library and grant it their internals; a separate namespace keeps
// the two copies from colliding in test assemblies that see both.

#if NESTEDSET_SAMPLE
namespace Doka.EntityFrameworkCore.NestedSet.Samples;
#else
namespace Doka.EntityFrameworkCore.NestedSet.Testing;
#endif

/// <summary>Builds the MySQL and MariaDB server containers shared by the tests and the samples.</summary>
internal static class DatabaseContainers
{
    private const string MariaDbRootPassword = "nestedset-test-password";
    private const string MariaDbDatabase = "nestedset";

    // WHY: Tests run with the same server character set and collation as docker/compose.yml, so Unicode up to
    // emoji goes through EF Core the way it does against the local servers. Migration scenarios share the
    // assembly's server with every other test; a full MariaDB run used 192 connections, above the default of 151.
    private static readonly string[] s_serverOptions =
        ["--character-set-server=utf8mb4", "--collation-server=utf8mb4_unicode_ci", "--max-connections=500"];

    /// <summary>Builds a MySQL server whose root account can create the databases of each caller.</summary>
    /// <param name="image">The pinned image reference.</param>
    /// <returns>The unstarted container.</returns>
    internal static MySqlContainer CreateMySql(
        string image
    ) => new MySqlBuilder(image)
        .WithUsername("root")
        .WithCommand(s_serverOptions)
        .Build();

    /// <summary>Builds a MariaDB server whose root account can create the databases of each caller.</summary>
    /// <param name="image">The pinned image reference.</param>
    /// <returns>The unstarted container.</returns>
    internal static IContainer CreateMariaDb(
        string image
    ) => new ContainerBuilder(image)
        .WithEnvironment("MARIADB_ROOT_PASSWORD", MariaDbRootPassword)
        .WithEnvironment("MARIADB_DATABASE", MariaDbDatabase)
        .WithPortBinding(3306, true)
        .WithCommand(s_serverOptions)
        .WithWaitStrategy(
            Wait
                .ForUnixContainer()
                .UntilCommandIsCompleted(
                    "mariadb",
                    "--protocol=tcp",
                    "-h127.0.0.1",
                    "-uroot",
                    "-p" + MariaDbRootPassword,
                    "-e",
                    "SELECT 1"))
        .Build();

    /// <summary>Gets the root connection of a started MariaDB container.</summary>
    /// <param name="container">A container built by <see cref="CreateMariaDb" />.</param>
    /// <returns>The connection string of its initial database.</returns>
    internal static string MariaDbConnectionString(
        IContainer container
    ) => $"Server={container.Hostname};Port={container.GetMappedPublicPort(3306)};"
        + $"Database={MariaDbDatabase};User ID=root;Password={MariaDbRootPassword};";
}

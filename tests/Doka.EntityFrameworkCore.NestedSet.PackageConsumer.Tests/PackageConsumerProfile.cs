namespace Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests;

/// <summary>Names the packages, the consumers and what each consumer may resolve.</summary>
internal static class PackageConsumerProfile
{
    /// <summary>The core package without an ORM dependency.</summary>
    internal const string Core = "Doka.NestedSet";

    /// <summary>The provider-independent EF Core package.</summary>
    internal const string EntityFrameworkCore = "Doka.EntityFrameworkCore.NestedSet";

    /// <summary>The MySQL and MariaDB adapter package.</summary>
    internal const string MySql = "Doka.EntityFrameworkCore.NestedSet.MySql";

    /// <summary>The PostgreSQL adapter package.</summary>
    internal const string Postgres = "Doka.EntityFrameworkCore.NestedSet.Postgres";

    /// <summary>The SQLite adapter package.</summary>
    internal const string Sqlite = "Doka.EntityFrameworkCore.NestedSet.Sqlite";

    /// <summary>The SQL Server adapter package.</summary>
    internal const string SqlServer = "Doka.EntityFrameworkCore.NestedSet.SqlServer";

    /// <summary>Gets the six shipped packages.</summary>
    internal static string[] PackageIds { get; } = [Core, EntityFrameworkCore, MySql, Postgres, Sqlite, SqlServer];

    /// <summary>Gets the native EF Core provider package of each adapter package.</summary>
    internal static IReadOnlyDictionary<string, string> NativeProviders { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [MySql] = "Doka.EntityFrameworkCore.MySql",
            [Postgres] = "Npgsql.EntityFrameworkCore.PostgreSQL",
            [Sqlite] = "Microsoft.EntityFrameworkCore.Sqlite",
            [SqlServer] = "Microsoft.EntityFrameworkCore.SqlServer",
        };

    /// <summary>Gets the consumer directories under <c>eng/package-consumer</c>.</summary>
    internal static string[] Consumers { get; } =
        ["Core", "EntityFrameworkCore", "MySql", "Postgres", "Sqlite", "SqlServer", "FileSystem"];

    /// <summary>Gets the packages each consumer references directly.</summary>
    /// <param name="consumer">The consumer directory.</param>
    /// <returns>The directly referenced shipped packages.</returns>
    private static string[] DirectPackages(
        string consumer
    ) => consumer switch
    {
        "Core" => [Core],
        "EntityFrameworkCore" => [EntityFrameworkCore],
        "MySql" => [MySql],
        "Postgres" => [Postgres],
        "Sqlite" => [Sqlite],
        "SqlServer" => [SqlServer],
        "FileSystem" => [MySql, Sqlite],
        _ => throw new ArgumentOutOfRangeException(nameof(consumer), consumer, "Unknown consumer."),
    };

    /// <summary>Gets the shipped packages a consumer must resolve: its direct packages and their closure.</summary>
    /// <param name="consumer">The consumer directory.</param>
    /// <returns>The expected shipped packages.</returns>
    internal static string[] ExpectedPackages(
        string consumer
    )
    {
        var direct = DirectPackages(consumer);

        return direct is [Core]
            ? [Core]
            : [Core, EntityFrameworkCore, .. direct.Where(static id => id != EntityFrameworkCore)];
    }

    /// <summary>Gets the arguments the consumer program runs with.</summary>
    /// <param name="consumer">The consumer directory.</param>
    /// <returns>The arguments after the run separator, or none.</returns>
    internal static string[] RunArguments(
        string consumer
    ) => consumer == "FileSystem"
        ? ["--", "--provider", "sqlite"]
        : [];
}

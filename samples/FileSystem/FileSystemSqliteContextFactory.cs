namespace Doka.EntityFrameworkCore.NestedSet.Samples.FileSystem;

/// <summary>Builds SQLite options for EF tooling without touching the database file.</summary>

// WHY: EF Core design tooling creates this factory by reflection. The FileSystem package consumer links this file
// without JetBrains.Annotations, so a local suppression replaces [UsedImplicitly].
// ReSharper disable once UnusedType.Global
public sealed class FileSystemSqliteContextFactory : IDesignTimeDbContextFactory<FileSystemSqliteContext>
{
    /// <inheritdoc />
    public FileSystemSqliteContext CreateDbContext(
        string[] args
    )
    {
        ArgumentNullException.ThrowIfNull(args);

        var configuration = SampleDatabaseConfiguration.Create("filesystem", SampleProvider.Sqlite);

        return new FileSystemSqliteContext(configuration.CreateOptions<FileSystemSqliteContext>());
    }
}

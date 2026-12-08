using Microsoft.Data.Sqlite;

namespace Doka.EntityFrameworkCore.NestedSet.Samples.Tests;

/// <summary>Owns a temporary SQLite directory for one test and removes it afterwards.</summary>
internal sealed class SampleDirectory : IDisposable
{
    /// <summary>Creates a new empty directory.</summary>
    public SampleDirectory()
    {
        Path = Directory.CreateTempSubdirectory("nestedset-sample-")
            .FullName;
    }

    /// <summary>Gets the directory path.</summary>
    public string Path { get; }

    /// <summary>Removes the directory and the sample databases in it.</summary>
    public void Dispose()
    {
        // WHY: SQLite pools file handles per connection string; release them before deleting the files.
        SqliteConnection.ClearAllPools();
        Directory.Delete(Path, recursive: true);
    }
}

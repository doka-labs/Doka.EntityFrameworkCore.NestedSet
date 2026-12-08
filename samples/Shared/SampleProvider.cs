namespace Doka.EntityFrameworkCore.NestedSet.Samples;

/// <summary>Identifies the documented local database routes for the console samples.</summary>
internal enum SampleProvider
{
    /// <summary>Uses Doka with a MariaDB server, by default MariaDB 12.3.</summary>
    MariaDb,

    /// <summary>Uses Doka with a MySQL server, by default MySQL 8.4.</summary>
    MySql,

    /// <summary>Uses a persistent, sample-owned SQLite file.</summary>
    Sqlite,
}

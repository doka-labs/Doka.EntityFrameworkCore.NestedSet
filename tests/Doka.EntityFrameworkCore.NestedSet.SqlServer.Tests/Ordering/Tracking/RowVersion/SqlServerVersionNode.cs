namespace Doka.EntityFrameworkCore.NestedSet.Tests.SqlServer;

/// <summary>A generated-key hierarchy with a database-generated token changed by every real UPDATE.</summary>
public sealed class SqlServerVersionNode : IScopedNestedSetNode<int, Guid, int>
{
    /// <summary>Gets or initializes the direct parent key.</summary>
    public int? ParentId { get; init; }

    /// <summary>Gets or sets the sort criterion.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or initializes the native SQL Server concurrency token.</summary>
    public byte[] Version { get; init; } = [];

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    /// <inheritdoc />
    public int Id { get; init; }

    /// <summary>Gets or initializes the isolated forest scope.</summary>
    public int Scope { get; init; } = 1;

    /// <inheritdoc />
    public long Left { get; init; }

    /// <inheritdoc />
    public long Right { get; init; }

    /// <inheritdoc />
    public int Depth { get; init; }

    /// <inheritdoc />
    public long Position { get; init; }
}

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Receives its key and optional sort value from the database during the shared insertion save.</summary>
public sealed class BulkGeneratedNode : IScopedNestedSetNode<int, Guid, int>
{
    /// <summary>Gets or initializes the nullable immediate foreign key.</summary>
    public int? ParentId { get; init; }

    /// <summary>Gets or sets the provider-generated default or caller-assigned sort value.</summary>
    public string? Name { get; set; }

    /// <summary>Gets or initializes the SQLite trigger-generated optimistic-concurrency token.</summary>
    public int Version { get; init; }

    /// <summary>
    /// Gets or initializes inline complex payload whose generated leaves follow the mapped value contract.
    /// </summary>
    public BulkGeneratedDetails Details { get; init; } = new();

    /// <summary>
    /// Gets or initializes SQLite JSON complex elements used to verify complete mapped-value rollback.
    /// </summary>
    public List<BulkGeneratedDetails> History { get; init; } = [];

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    /// <inheritdoc />
    public int Id { get; init; }

    /// <summary>Gets or initializes the isolated forest scope.</summary>
    public int Scope { get; init; }

    /// <inheritdoc />
    public long Left { get; init; }

    /// <inheritdoc />
    public long Right { get; init; }

    /// <inheritdoc />
    public int Depth { get; init; }

    /// <inheritdoc />
    public long Position { get; init; }
}

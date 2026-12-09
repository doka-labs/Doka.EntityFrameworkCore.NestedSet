namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Receives database identities while retaining explicit input sibling order.</summary>
public sealed class BulkManualNode : IScopedNestedSetNode<int, Guid, int>
{
    /// <summary>Gets or initializes the immediate nullable parent foreign key.</summary>
    public int? ParentId { get; init; }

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

namespace Doka.EntityFrameworkCore.NestedSet.Benchmarks;

/// <summary>Provides a synthetic hierarchy whose scope is an ordinary tracked principal's key.</summary>
internal sealed class PreparedOwnerNode : IScopedNestedSetNode<int, Guid, int>
{
    /// <summary>Gets or initializes the direct parent key within one tree.</summary>
    public int? ParentId { get; init; }

    /// <summary>Gets or initializes synthetic application payload with no ordering semantics.</summary>
    public string Name { get; init; } = string.Empty;

    /// <inheritdoc />
    public int Id { get; init; }

    /// <summary>Gets or initializes the independently maintained tree identity.</summary>
    public Guid TreeId { get; init; }

    /// <summary>Gets or initializes the persisted external owner key used as the hierarchy scope.</summary>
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

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Represents a hierarchy whose typed tree registries serialize concurrent structural writers.</summary>
public sealed class ConcurrentNode : IScopedNestedSetNode<int, Guid, int>
{
    /// <summary>Gets or initializes the application partition containing the tree.</summary>
    public int Tree { get; init; }

    /// <summary>Gets or initializes the direct parent, or null for the tree root.</summary>
    public int? ParentId { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    /// <inheritdoc />
    public int Id { get; init; }

    /// <inheritdoc />
    public long Left { get; init; }

    /// <inheritdoc />
    public long Right { get; init; }

    /// <inheritdoc />
    public int Depth { get; init; }

    /// <inheritdoc />
    public long Position { get; init; }

    int IScopedNestedSetNode<int, Guid, int>.Scope => Tree;
}

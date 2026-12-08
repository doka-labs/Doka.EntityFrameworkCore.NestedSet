namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Represents a hierarchy node whose array key must be compared by value.</summary>
public sealed class BinaryNode : IScopedNestedSetNode<byte[], Guid, int>
{
    /// <summary>Gets or initializes the isolated hierarchy scope.</summary>
    public int Tree { get; init; }

    /// <summary>Gets or initializes the parent key, or null for a root.</summary>
    public byte[]? ParentId { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    int IScopedNestedSetNode<byte[], Guid, int>.Scope => Tree;

    /// <inheritdoc />
    public byte[] Id { get; init; } = [];

    /// <inheritdoc />
    public long Left { get; init; }

    /// <inheritdoc />
    public long Right { get; init; }

    /// <inheritdoc />
    public int Depth { get; init; }

    /// <inheritdoc />
    public long Position { get; init; }
}

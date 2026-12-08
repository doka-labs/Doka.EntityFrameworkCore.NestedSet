namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Provides mapped scalar inputs for exact BulkStageBinaryParent callback-guard regression tests.</summary>
public sealed class BulkStageBinaryParent : IScopedNestedSetNode<byte[], Guid, int>
{
    /// <summary>Gets or initializes the nullable direct parent identity.</summary>
    public byte[]? ParentId { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    /// <inheritdoc />
    public byte[] Id { get; init; } = [];

    /// <summary>Gets or initializes the configured forest scope.</summary>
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

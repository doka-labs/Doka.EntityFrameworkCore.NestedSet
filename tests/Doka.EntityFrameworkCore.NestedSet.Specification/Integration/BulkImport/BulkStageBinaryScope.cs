namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Provides mapped scalar inputs for exact BulkStageBinaryScope callback-guard regression tests.</summary>
public sealed class BulkStageBinaryScope : IScopedNestedSetNode<int, Guid, byte[]>
{
    /// <summary>Gets or initializes the nullable direct parent identity.</summary>
    public int? ParentId { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    /// <inheritdoc />
    public int Id { get; set; }

    /// <summary>Gets or sets the configured forest scope.</summary>
    public byte[] Scope { get; set; } = [];

    /// <inheritdoc />
    public long Left { get; init; }

    /// <inheritdoc />
    public long Right { get; init; }

    /// <inheritdoc />
    public int Depth { get; init; }

    /// <inheritdoc />
    public long Position { get; init; }
}

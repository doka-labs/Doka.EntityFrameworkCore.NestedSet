namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Provides mapped scalar inputs for exact BulkStageTextNode callback-guard regression tests.</summary>
public sealed class BulkStageTextNode : IScopedNestedSetNode<string, Guid, string>
{
    /// <summary>Gets or sets the nullable direct parent identity.</summary>
    public string? ParentId { get; set; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    /// <inheritdoc />
    public string Id { get; init; } = "";

    /// <summary>Gets or sets the configured forest scope.</summary>
    public string Scope { get; set; } = "";

    /// <inheritdoc />
    public long Left { get; set; }

    /// <inheritdoc />
    public long Right { get; set; }

    /// <inheritdoc />
    public int Depth { get; set; }

    /// <inheritdoc />
    public long Position { get; set; }
}

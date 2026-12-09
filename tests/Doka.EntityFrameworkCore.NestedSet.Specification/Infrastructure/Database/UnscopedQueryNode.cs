namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Represents a scopeless hierarchy with an application-owned visibility filter.</summary>
public sealed class UnscopedQueryNode
{
    /// <summary>Gets or initializes the application-assigned node identity.</summary>
    public int Id { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    /// <summary>Gets or sets the direct parent identity, or null for the root.</summary>
    public int? ParentId { get; set; }

    /// <summary>Gets or initializes the inclusive left boundary.</summary>
    public long Left { get; init; }

    /// <summary>Gets or initializes the inclusive right boundary.</summary>
    public long Right { get; init; }

    /// <summary>Gets or initializes the zero-based depth.</summary>
    public int Depth { get; init; }

    /// <summary>Gets or initializes the zero-based sibling position.</summary>
    public long Position { get; init; }

    /// <summary>Gets or initializes whether the application query filter exposes this node.</summary>
    public bool Visible { get; init; }
}

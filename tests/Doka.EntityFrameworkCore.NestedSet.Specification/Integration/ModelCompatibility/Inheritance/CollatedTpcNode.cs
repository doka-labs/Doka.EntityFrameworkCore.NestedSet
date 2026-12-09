namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Shares inherited identity properties across two concrete tables with different Scope equality.</summary>
internal abstract class CollatedTpcNode
{
    /// <summary>Gets or initializes the assigned key shared in metadata but stored in each concrete table.</summary>
    internal string Id { get; init; } = string.Empty;

    /// <summary>Gets or initializes the independently stored namespace of each tree.</summary>
    internal string Scope { get; init; } = string.Empty;

    /// <summary>Gets or initializes the complete tree identity inside its Scope.</summary>
    internal Guid TreeId { get; init; }

    /// <summary>Gets or initializes the optional direct parent under the concrete table's key comparison.</summary>
    internal string? ParentId { get; init; }

    /// <summary>Gets or initializes the inclusive left boundary.</summary>
    internal long Left { get; init; }

    /// <summary>Gets or initializes the inclusive right boundary.</summary>
    internal long Right { get; init; }

    /// <summary>Gets or initializes the zero-based depth.</summary>
    internal int Depth { get; init; }

    /// <summary>Gets or initializes the dense sibling position.</summary>
    internal long Position { get; init; }

    /// <summary>Gets or initializes application payload preserved across failed hierarchy writes.</summary>
    internal string Name { get; init; } = string.Empty;
}

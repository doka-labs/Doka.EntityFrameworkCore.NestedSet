namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Represents one hierarchy node with a converted reference-type scope.</summary>
internal sealed class BroadScopeNode
{
    /// <summary>Gets or sets the forest scope.</summary>
    internal BroadScope Scope { get; set; } = null!;

    /// <summary>Gets or initializes the node key within its scope.</summary>
    internal int Id { get; init; }

    /// <summary>Gets or sets the stable tree identity.</summary>
    internal Guid TreeId { get; set; }

    /// <summary>Gets or sets the parent key.</summary>
    internal int? ParentId { get; set; }

    /// <summary>Gets or initializes the inclusive left boundary.</summary>
    internal long Left { get; init; }

    /// <summary>Gets or initializes the inclusive right boundary.</summary>
    internal long Right { get; init; }

    /// <summary>Gets or initializes the zero-based depth.</summary>
    internal int Depth { get; init; }

    /// <summary>Gets or initializes the dense sibling position.</summary>
    internal long Position { get; init; }

    /// <summary>Gets or sets the configured sibling ordering value.</summary>
    internal string Name { get; set; } = "";
}

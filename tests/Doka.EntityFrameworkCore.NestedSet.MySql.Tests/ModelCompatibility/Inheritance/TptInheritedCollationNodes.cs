namespace Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

/// <summary>Stores every structural identity and coordinate in the ancestor table of a TPT hierarchy.</summary>
internal abstract class TptInheritedCollationNode
{
    /// <summary>Gets or initializes the assigned string node key.</summary>
    internal string Id { get; init; } = string.Empty;

    /// <summary>Gets or initializes the native Scope owning the complete tree.</summary>
    internal string Scope { get; init; } = string.Empty;

    /// <summary>Gets or initializes the stable tree identity within the Scope.</summary>
    internal Guid TreeId { get; init; }

    /// <summary>Gets or sets the optional direct-parent string key.</summary>
    internal string? ParentId { get; set; }

    /// <summary>Gets or initializes the inclusive left boundary.</summary>
    internal long Left { get; init; }

    /// <summary>Gets or initializes the inclusive right boundary.</summary>
    internal long Right { get; init; }

    /// <summary>Gets or initializes the zero-based depth.</summary>
    internal int Depth { get; init; }

    /// <summary>Gets or initializes the dense sibling position.</summary>
    internal long Position { get; init; }

    /// <summary>Gets or sets application payload stored alongside the structural columns.</summary>
    internal string Name { get; set; } = string.Empty;
}

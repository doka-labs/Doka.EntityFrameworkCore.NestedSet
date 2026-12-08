namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Represents an ordered hierarchy whose converted NodeKey has no provider collection transport.</summary>
internal sealed class OrderedStrongIdNode
{
    /// <summary>Gets or initializes the strongly typed node identity.</summary>
    internal StrongNodeId Id { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    internal Guid TreeId { get; init; }

    /// <summary>Gets or initializes the strongly typed direct parent identity.</summary>
    internal StrongNodeId? ParentId { get; init; }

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

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Represents a hierarchy with converted node and parent keys.</summary>
internal sealed class BroadNodeKeyNode
{
    /// <summary>Gets or sets the node identity.</summary>
    internal BroadNodeKey Id { get; set; } = null!;

    /// <summary>Gets or initializes the stable tree identity.</summary>
    internal Guid TreeId { get; init; }

    /// <summary>Gets or sets the parent identity.</summary>
    internal BroadNodeKey? ParentId { get; set; }

    /// <summary>Gets or initializes the inclusive left boundary.</summary>
    internal long Left { get; init; }

    /// <summary>Gets or initializes the inclusive right boundary.</summary>
    internal long Right { get; init; }

    /// <summary>Gets or initializes the zero-based depth.</summary>
    internal int Depth { get; init; }

    /// <summary>Gets or initializes the dense sibling position.</summary>
    internal long Position { get; init; }

    /// <summary>Gets or initializes the sibling sort value when ordering is configured.</summary>
    internal string Name { get; init; } = "";
}

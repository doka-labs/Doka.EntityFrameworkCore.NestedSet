namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Represents a hierarchy principal sharing its physical row with optional payload metadata.</summary>
internal sealed class TableSplitNode
{
    /// <summary>Gets or initializes the stable identity.</summary>
    internal int Id { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    internal Guid TreeId { get; init; }

    /// <summary>Gets or initializes the direct parent identity.</summary>
    internal int? ParentId { get; init; }

    /// <summary>Gets or initializes the inclusive left boundary.</summary>
    internal long Left { get; init; }

    /// <summary>Gets or initializes the inclusive right boundary.</summary>
    internal long Right { get; init; }

    /// <summary>Gets or initializes the zero-based depth.</summary>
    internal int Depth { get; init; }

    /// <summary>Gets or initializes the dense sibling position.</summary>
    internal long Position { get; init; }

    /// <summary>Gets or initializes application payload.</summary>
    internal string Name { get; init; } = "";
}

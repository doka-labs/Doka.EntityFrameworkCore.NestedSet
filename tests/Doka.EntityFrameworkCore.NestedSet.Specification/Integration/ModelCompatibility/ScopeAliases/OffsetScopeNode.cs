namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Maps two database-distinct scope values that represent the same instant.</summary>
internal sealed class OffsetScopeNode
{
    /// <summary>Gets or initializes the forest scope including its UTC offset.</summary>
    internal DateTimeOffset Scope { get; init; }

    /// <summary>Gets or initializes the node key within its scope.</summary>
    internal int Id { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    internal Guid TreeId { get; init; }

    /// <summary>Gets or initializes the parent key.</summary>
    internal int? ParentId { get; init; }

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

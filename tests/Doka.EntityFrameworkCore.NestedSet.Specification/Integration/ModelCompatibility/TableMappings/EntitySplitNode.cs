namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Represents one entity split between payload and hierarchy table fragments.</summary>
internal sealed class EntitySplitNode
{
    /// <summary>Gets or initializes the shared fragment primary key and NodeKey.</summary>
    internal int Id { get; init; }

    /// <summary>Gets or initializes payload stored in the primary fragment.</summary>
    internal string Name { get; init; } = "";

    /// <summary>Gets or initializes the stable tree identity in the hierarchy fragment.</summary>
    internal Guid TreeId { get; init; }

    /// <summary>Gets or initializes the direct parent identity in the hierarchy fragment.</summary>
    internal int? ParentId { get; init; }

    /// <summary>Gets or initializes the inclusive left boundary in the hierarchy fragment.</summary>
    internal long Left { get; init; }

    /// <summary>Gets or initializes the inclusive right boundary in the hierarchy fragment.</summary>
    internal long Right { get; init; }

    /// <summary>Gets or initializes the zero-based depth in the hierarchy fragment.</summary>
    internal int Depth { get; init; }

    /// <summary>Gets or initializes the dense sibling position in the hierarchy fragment.</summary>
    internal long Position { get; init; }
}

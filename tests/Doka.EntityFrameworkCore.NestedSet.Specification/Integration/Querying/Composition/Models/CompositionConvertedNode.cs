namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Uses converted identities and a nullable converted parent within an independently scoped tree.</summary>
internal sealed class CompositionConvertedNode
{
    /// <summary>Gets or initializes the scope component of the relational identity.</summary>
    internal Guid Scope { get; init; }

    /// <summary>Gets or initializes the converted node key, including the valid zero value.</summary>
    internal CompositionNodeKey Id { get; init; }

    /// <summary>Gets or initializes the converted nullable parent key.</summary>
    internal CompositionNodeKey? ParentId { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    internal Guid TreeId { get; init; }

    /// <summary>Gets or initializes the inclusive left boundary.</summary>
    internal long Left { get; init; }

    /// <summary>Gets or initializes the inclusive right boundary.</summary>
    internal long Right { get; init; }

    /// <summary>Gets or initializes the stored structural depth.</summary>
    internal int Depth { get; init; }

    /// <summary>Gets or initializes the sibling position.</summary>
    internal long Position { get; init; }
}

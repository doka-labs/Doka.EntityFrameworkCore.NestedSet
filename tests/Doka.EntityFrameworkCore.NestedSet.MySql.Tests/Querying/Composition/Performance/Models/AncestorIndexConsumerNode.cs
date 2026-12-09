namespace Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

/// <summary>Maps only the scalar hierarchy coordinates used by the native regression.</summary>
internal sealed class AncestorIndexConsumerNode
{
    /// <summary>Gets or initializes the globally unique node key.</summary>
    public int Id { get; init; }

    /// <summary>Gets or initializes the fixture scope.</summary>
    public int Scope { get; init; }

    /// <summary>Gets or initializes the tree identity.</summary>
    public int Tree { get; init; }

    /// <summary>Gets or initializes the independently seeded direct parent.</summary>
    public int? Parent { get; init; }

    /// <summary>Gets or initializes the opening traversal coordinate.</summary>
    public long Left { get; init; }

    /// <summary>Gets or initializes the closing traversal coordinate.</summary>
    public long Right { get; init; }

    /// <summary>Gets or initializes the independently seeded depth.</summary>
    public int Depth { get; init; }

    /// <summary>Gets or initializes the sibling position.</summary>
    public long Position { get; init; }

    /// <summary>Gets or initializes the database-generated width classification.</summary>
    public bool IsNonLeaf { get; init; }
}

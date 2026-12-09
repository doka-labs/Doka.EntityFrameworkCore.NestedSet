namespace Doka.EntityFrameworkCore.NestedSet.Tests.Sqlite;

/// <summary>Represents a hierarchy whose NodeKey and Parent use the same strongly typed ID conversion.</summary>
internal sealed class StrongIdNode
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

    /// <summary>Gets or initializes application payload.</summary>
    internal string Name { get; init; } = "";
}

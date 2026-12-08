using System;

namespace Doka.NestedSet.PackageConsumers;

/// <summary>Declares ordinary payload and the public structural node contract used by each adapter probe.</summary>
internal sealed class Node : INestedSetNode<int, Guid>
{
    /// <summary>Gets application payload.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the direct parent identity.</summary>
    public int? ParentId { get; init; }

    /// <summary>Gets the database-generated node identity.</summary>
    public int Id { get; init; }

    /// <summary>Gets the independently identified tree.</summary>
    public Guid TreeId { get; init; }

    /// <summary>Gets the left boundary maintained by NestedSet.</summary>
    public long Left { get; init; }

    /// <summary>Gets the right boundary maintained by NestedSet.</summary>
    public long Right { get; init; }

    /// <summary>Gets structural depth.</summary>
    public int Depth { get; init; }

    /// <summary>Gets sibling position.</summary>
    public long Position { get; init; }
}

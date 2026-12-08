namespace Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

/// <summary>Exercises every hierarchy identity role with a native binary column.</summary>
internal sealed class GuidBinaryStorageNode
{
    /// <summary>Gets or initializes the assigned node identity.</summary>
    internal Guid Id { get; init; }

    /// <summary>Gets or initializes the independent application partition.</summary>
    internal Guid Scope { get; init; }

    /// <summary>Gets or initializes the tree identity within its partition.</summary>
    internal Guid TreeId { get; init; }

    /// <summary>Gets or initializes the nullable direct parent identity.</summary>
    internal Guid? ParentId { get; init; }

    /// <summary>Gets or initializes the inclusive left boundary.</summary>
    internal long Left { get; init; }

    /// <summary>Gets or initializes the inclusive right boundary.</summary>
    internal long Right { get; init; }

    /// <summary>Gets or initializes the zero-based depth.</summary>
    internal int Depth { get; init; }

    /// <summary>Gets or initializes the dense sibling position.</summary>
    internal long Position { get; init; }

    /// <summary>Gets or sets the ordering payload used by coordinated saves.</summary>
    internal string Name { get; set; } = "Initial";
}

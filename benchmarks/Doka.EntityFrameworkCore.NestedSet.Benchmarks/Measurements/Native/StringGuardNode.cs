namespace Doka.EntityFrameworkCore.NestedSet.Benchmarks;

/// <summary>Stores the exact StringGuardNode key and nullable-parent shape used by a native guard workload.</summary>
internal sealed class StringGuardNode
{
    /// <summary>Gets or initializes the assigned node key.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>Gets or initializes the independently protected tree identity.</summary>
    public Guid TreeId { get; init; }

    /// <summary>Gets or initializes the direct nullable parent key.</summary>
    public string? ParentId { get; init; }

    /// <summary>Gets or initializes the left traversal boundary.</summary>
    public long Left { get; init; }

    /// <summary>Gets or initializes the right traversal boundary.</summary>
    public long Right { get; init; }

    /// <summary>Gets or initializes the root-relative depth.</summary>
    public int Depth { get; init; }

    /// <summary>Gets or initializes the sibling position.</summary>
    public long Position { get; init; }

    /// <summary>Gets or initializes the ordinary application payload.</summary>
    public string Name { get; init; } = string.Empty;
}

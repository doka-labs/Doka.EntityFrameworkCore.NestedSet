namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>An optional-interface entity with a restrictive self-referencing foreign key.</summary>
public sealed class ConstrainedNode : IScopedNestedSetNode<int, Guid, int>
{
    /// <summary>Gets or initializes the isolated forest scope.</summary>
    public int Tree { get; init; }

    /// <summary>Gets or initializes the direct parent key, or null for a root.</summary>
    public int? ParentId { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    int IScopedNestedSetNode<int, Guid, int>.Scope => Tree;

    /// <summary>Gets or initializes the application-assigned primary key.</summary>
    public int Id { get; init; }

    /// <summary>Gets or initializes the left interval boundary.</summary>
    public long Left { get; init; }

    /// <summary>Gets or initializes the right interval boundary.</summary>
    public long Right { get; init; }

    /// <summary>Gets or initializes the zero-based depth from the forest root.</summary>
    public int Depth { get; init; }

    /// <summary>Gets or initializes the zero-based position among siblings.</summary>
    public long Position { get; init; }
}

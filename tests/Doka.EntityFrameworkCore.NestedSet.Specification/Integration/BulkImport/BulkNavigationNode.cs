namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Maps a full CLR self-navigation graph to verify that failed imports leave input graphs reusable.</summary>
public sealed class BulkNavigationNode : IScopedNestedSetNode<int, Guid, int>
{
    /// <summary>Gets or initializes the nullable parent foreign key.</summary>
    public int? ParentId { get; init; }

    /// <summary>Gets or initializes the optional mapped parent navigation.</summary>
    public BulkNavigationNode? Parent { get; init; }

    /// <summary>Gets the initially empty mapped child navigation.</summary>
    public List<BulkNavigationNode> Children { get; } = [];

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    /// <inheritdoc />
    public int Id { get; init; }

    /// <summary>Gets or initializes the isolated forest scope.</summary>
    public int Scope { get; init; }

    /// <inheritdoc />
    public long Left { get; init; }

    /// <inheritdoc />
    public long Right { get; init; }

    /// <inheritdoc />
    public int Depth { get; init; }

    /// <inheritdoc />
    public long Position { get; init; }
}

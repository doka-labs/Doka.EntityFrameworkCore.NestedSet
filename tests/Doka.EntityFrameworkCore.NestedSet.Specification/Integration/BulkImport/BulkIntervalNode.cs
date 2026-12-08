namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Exercises identity generation, ordinary payload retention and final computed-value refresh.</summary>
public sealed class BulkIntervalNode : IScopedNestedSetNode<int, Guid, int>
{
    /// <summary>Gets or initializes the immediate parent identity.</summary>
    public int? ParentId { get; init; }

    /// <summary>Gets or initializes the default generated during insertion.</summary>
    public string? Name { get; init; }

    /// <summary>Gets or sets ordinary application data that the final scalar refresh must not project.</summary>
    public string? Payload { get; set; }

    /// <summary>Gets or initializes the computed optimistic-concurrency token.</summary>
    public int Version { get; init; }

    /// <summary>Gets or initializes complex payload containing default and update-generated values.</summary>
    public BulkGeneratedDetails Details { get; init; } = new();

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    /// <inheritdoc />
    public int Id { get; init; }

    /// <summary>Gets or initializes the independent forest scope.</summary>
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

namespace Doka.EntityFrameworkCore.NestedSet.Benchmarks;

/// <summary>Stores representative application payload and all independently maintained structural roles.</summary>
public sealed class BenchmarkNode : IScopedNestedSetNode<int, Guid, int>
{
    /// <summary>Gets or sets the direct parent key.</summary>
    public int? ParentId { get; set; }

    /// <summary>Gets or sets the deterministic sibling sort value.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or initializes the one-kibibyte payload materialized by full-entity queries.</summary>
    public string Payload { get; init; } = string.Empty;

    /// <inheritdoc />
    public int Id { get; init; }

    /// <summary>Gets or sets the independent tree identity.</summary>
    public Guid TreeId { get; set; }

    /// <summary>Gets or initializes the application partition.</summary>
    public int Scope { get; init; } = 1;

    /// <inheritdoc />
    public long Left { get; init; }

    /// <inheritdoc />
    public long Right { get; init; }

    /// <inheritdoc />
    public int Depth { get; init; }

    /// <inheritdoc />
    public long Position { get; init; }
}

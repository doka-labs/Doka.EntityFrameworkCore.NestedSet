namespace Doka.EntityFrameworkCore.NestedSet.Tests.SqlServer;

/// <summary>Shares structural roles and payload across the configured base owner and its concrete subtypes.</summary>
public class DerivedVersionBaseNode : IScopedNestedSetNode<int, Guid, int>
{
    /// <summary>Gets or sets the optional direct parent's node key.</summary>
    public int? ParentId { get; set; }

    /// <summary>Gets or sets the sibling ordering value.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets ordinary payload excluded from structural refresh projections.</summary>
    public string Payload { get; set; } = "Unchanged payload";

    /// <inheritdoc />
    public int Id { get; init; }

    /// <inheritdoc />
    public Guid TreeId { get; init; }

    /// <inheritdoc />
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

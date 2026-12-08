namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>A current persisted hierarchy row using stable tree identity and Int64 coordinates.</summary>
public sealed class MigrationNode
{
    /// <summary>Gets or initializes the application-assigned primary key.</summary>
    public int NodeId { get; init; }

    /// <summary>Gets or initializes the application scope that partitions tree identities.</summary>
    public int Scope { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public int TreeId { get; init; }

    /// <summary>Gets or sets the direct parent identifier.</summary>
    public int? ParentId { get; set; }

    /// <summary>Gets or initializes the Int64 left interval boundary.</summary>
    public long Left { get; init; }

    /// <summary>Gets or initializes the Int64 right interval boundary.</summary>
    public long Right { get; init; }

    /// <summary>Gets or initializes the depth below the root.</summary>
    public int Depth { get; init; }

    /// <summary>Gets or initializes the Int64 sibling position.</summary>
    public long Position { get; init; }

    /// <summary>Gets or initializes data unrelated to the hierarchy's structural coordinates.</summary>
    public string Payload { get; init; } = "";

    /// <summary>Gets or initializes an application-owned secondary sibling-order value.</summary>
    public int Category { get; init; }
}

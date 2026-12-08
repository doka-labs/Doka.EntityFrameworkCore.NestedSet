namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>The pre-upgrade persisted hierarchy shape retained for migration compatibility tests.</summary>
public sealed class BaselineMigrationNode
{
    /// <summary>Gets or initializes the application-assigned primary key.</summary>
    public int NodeId { get; init; }

    /// <summary>Gets or initializes the historical forest identifier.</summary>
    public int Scope { get; init; }

    /// <summary>Gets or initializes the stable tree identity retained through the upgrade.</summary>
    public int TreeId { get; init; }

    /// <summary>Gets or initializes the direct parent identifier.</summary>
    public int? ParentId { get; init; }

    /// <summary>Gets or initializes the historical Int32 left interval boundary.</summary>
    public int Left { get; init; }

    /// <summary>Gets or initializes the historical Int32 right interval boundary.</summary>
    public int Right { get; init; }

    /// <summary>Gets or initializes the depth below the root.</summary>
    public int Depth { get; init; }

    /// <summary>Gets or initializes the historical Int32 sibling position.</summary>
    public int Position { get; init; }

    /// <summary>Gets or initializes data unrelated to hierarchy structure.</summary>
    public string Payload { get; init; } = "";

    /// <summary>Gets or initializes an application-owned secondary sibling-order value.</summary>
    public int Category { get; init; }
}

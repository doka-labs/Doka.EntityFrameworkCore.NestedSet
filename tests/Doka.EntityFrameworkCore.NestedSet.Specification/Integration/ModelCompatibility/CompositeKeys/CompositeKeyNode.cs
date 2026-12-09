namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Represents a scoped hierarchy with a composite EF primary key and a scalar alternate NodeKey.</summary>
internal sealed class CompositeKeyNode
{
    /// <summary>Gets or initializes the tenant component of both relational identities.</summary>
    internal int TenantId { get; init; }

    /// <summary>Gets or initializes the row-local primary-key component.</summary>
    internal int RowId { get; init; }

    /// <summary>Gets or initializes the stable scalar hierarchy identity.</summary>
    internal int NodeKey { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    internal Guid TreeId { get; init; }

    /// <summary>Gets or sets the direct parent NodeKey.</summary>
    internal int? ParentNodeKey { get; set; }

    /// <summary>Gets or initializes the inclusive left boundary.</summary>
    internal long Left { get; init; }

    /// <summary>Gets or initializes the inclusive right boundary.</summary>
    internal long Right { get; init; }

    /// <summary>Gets or initializes the zero-based depth.</summary>
    internal int Depth { get; init; }

    /// <summary>Gets or initializes the dense sibling position.</summary>
    internal long Position { get; init; }

    /// <summary>Gets or sets application payload.</summary>
    internal string Name { get; set; } = "";
}

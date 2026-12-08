namespace Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

/// <summary>Stores payload in one table and native string hierarchy identities in a secondary fragment.</summary>
internal sealed class EntitySplitCollationNode
{
    /// <summary>Gets or initializes the assigned node key repeated in both table fragments.</summary>
    internal string Id { get; init; } = string.Empty;

    /// <summary>Gets or initializes the Scope persisted only in the structural fragment.</summary>
    internal string Scope { get; init; } = string.Empty;

    /// <summary>Gets or initializes the stable tree identity within the Scope.</summary>
    internal Guid TreeId { get; init; }

    /// <summary>Gets or initializes the optional parent key in the structural fragment.</summary>
    internal string? ParentId { get; init; }

    /// <summary>Gets or initializes the inclusive left boundary.</summary>
    internal long Left { get; init; }

    /// <summary>Gets or initializes the inclusive right boundary.</summary>
    internal long Right { get; init; }

    /// <summary>Gets or initializes the zero-based depth.</summary>
    internal int Depth { get; init; }

    /// <summary>Gets or initializes the dense sibling position.</summary>
    internal long Position { get; init; }

    /// <summary>Gets or initializes application metadata in the primary payload fragment.</summary>
    internal string Name { get; init; } = string.Empty;

    /// <summary>Gets or initializes additional application payload in the primary fragment.</summary>
    internal string Payload { get; init; } = string.Empty;
}

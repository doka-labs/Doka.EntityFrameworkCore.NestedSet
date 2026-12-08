namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Represents a hierarchy with a native integer NodeKey and a case-insensitive text scope.</summary>
internal sealed class ScopeAliasNode
{
    /// <summary>Gets or initializes the native integer hierarchy identity.</summary>
    internal int Id { get; init; }

    /// <summary>Gets or initializes the tenant whose database comparison ignores letter case.</summary>
    internal string Scope { get; init; } = "";

    /// <summary>Gets or sets the stable tree identity.</summary>
    internal Guid TreeId { get; set; }

    /// <summary>Gets or initializes the direct parent identity.</summary>
    internal int? ParentId { get; init; }

    /// <summary>Gets or initializes the inclusive left boundary.</summary>
    internal long Left { get; init; }

    /// <summary>Gets or initializes the inclusive right boundary.</summary>
    internal long Right { get; init; }

    /// <summary>Gets or initializes the zero-based depth.</summary>
    internal int Depth { get; init; }

    /// <summary>Gets or initializes the dense sibling position.</summary>
    internal long Position { get; init; }

    /// <summary>Gets or sets the configured sibling ordering value.</summary>
    internal string Name { get; set; } = "";

    /// <summary>Copies persisted values under another spelling of the same database scope.</summary>
    internal ScopeAliasNode WithScope(
        string scope
    ) => new()
    {
        Id = Id,
        Scope = scope,
        TreeId = TreeId,
        ParentId = ParentId,
        Left = Left,
        Right = Right,
        Depth = Depth,
        Position = Position,
        Name = Name,
    };
}

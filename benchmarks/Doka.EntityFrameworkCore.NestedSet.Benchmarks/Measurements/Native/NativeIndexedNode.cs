namespace Doka.EntityFrameworkCore.NestedSet.Benchmarks;

/// <summary>Combines scoped hierarchy identity with owned and ordinary navigation payloads.</summary>
internal sealed class NativeIndexedNode
{
    /// <summary>Gets or initializes the scope component of the principal and dependent identities.</summary>
    internal Guid Scope { get; init; }

    /// <summary>Gets or initializes the assigned scope-local node key.</summary>
    internal int Id { get; init; }

    /// <summary>Gets or initializes the complete hierarchy's stable identity.</summary>
    internal Guid TreeId { get; init; }

    /// <summary>Gets or initializes the nullable scope-local parent key.</summary>
    internal int? ParentId { get; init; }

    /// <summary>Gets or initializes the inclusive left coordinate.</summary>
    internal long Left { get; init; }

    /// <summary>Gets or initializes the inclusive right coordinate.</summary>
    internal long Right { get; init; }

    /// <summary>Gets or initializes the stored structural depth.</summary>
    internal int Depth { get; init; }

    /// <summary>Gets or initializes the dense sibling position.</summary>
    internal long Position { get; init; }

    /// <summary>Gets or initializes whether the hierarchy query filter exposes this node.</summary>
    internal bool Visible { get; init; } = true;

    /// <summary>Gets or initializes the required reference owned by this principal.</summary>
    internal NativeIndexedDetail Details { get; init; } = new();

    /// <summary>Gets the automatically included owned collection.</summary>
    internal List<NativeIndexedTag> Tags { get; } = [];

    /// <summary>Gets the ordinary related collection projected explicitly by the application.</summary>
    internal List<NativeIndexedFact> Items { get; } = [];
}

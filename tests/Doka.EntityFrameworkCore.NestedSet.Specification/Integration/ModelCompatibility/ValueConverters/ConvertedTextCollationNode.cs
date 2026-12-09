namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Shares structural roles while retaining each key and parent's exact model types.</summary>
internal sealed class ConvertedTextCollationNode<TKey, TParent>
{
    /// <summary>Gets or initializes the assigned model key.</summary>
    internal TKey Id { get; init; } = default!;

    /// <summary>Gets or initializes the stable tree identity.</summary>
    internal Guid TreeId { get; init; }

    /// <summary>Gets or sets the nullable model parent key.</summary>
    internal TParent ParentId { get; set; } = default!;

    /// <summary>Gets or initializes the inclusive left boundary.</summary>
    internal long Left { get; init; }

    /// <summary>Gets or initializes the inclusive right boundary.</summary>
    internal long Right { get; init; }

    /// <summary>Gets or initializes the zero-based depth.</summary>
    internal int Depth { get; init; }

    /// <summary>Gets or initializes the dense sibling position.</summary>
    internal long Position { get; init; }

    /// <summary>Gets or sets the configured sibling ordering payload.</summary>
    internal string Name { get; set; } = string.Empty;
}

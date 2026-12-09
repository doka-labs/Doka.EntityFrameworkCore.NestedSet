namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>An optional-interface entity used to exercise string-key collation.</summary>
public sealed class TextNode : IScopedNestedSetNode<string, Guid, string>
{
    /// <summary>Gets or initializes the isolated forest scope.</summary>
    public string Tree { get; init; } = "";

    /// <summary>Gets or initializes the direct parent key, or null for a root.</summary>
    public string? ParentId { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    string IScopedNestedSetNode<string, Guid, string>.Scope => Tree;

    /// <summary>Gets or initializes the application-assigned primary key.</summary>
    public string Id { get; init; } = "";

    /// <summary>Gets or initializes the left interval boundary.</summary>
    public long Left { get; init; }

    /// <summary>Gets or initializes the right interval boundary.</summary>
    public long Right { get; init; }

    /// <summary>Gets or initializes the zero-based depth from the forest root.</summary>
    public int Depth { get; init; }

    /// <summary>Gets or initializes the zero-based position among siblings.</summary>
    public long Position { get; init; }
}

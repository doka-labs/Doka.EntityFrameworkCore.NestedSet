namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>A string-key hierarchy with deliberately different parent and primary-key collations.</summary>
public sealed class CompiledFolder : INestedSetNode<string, Guid>
{
    /// <summary>Gets or initializes the scope identifying the stable anchor.</summary>
    public string Scope { get; init; } = string.Empty;

    /// <summary>Gets or initializes a parent key that may use a case alias.</summary>
    public string? ParentId { get; init; }

    /// <summary>Gets or sets the sibling sort criterion.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    /// <inheritdoc />
    public string Id { get; init; } = string.Empty;

    /// <inheritdoc />
    public long Left { get; init; }

    /// <inheritdoc />
    public long Right { get; init; }

    /// <inheritdoc />
    public int Depth { get; init; }

    /// <inheritdoc />
    public long Position { get; init; }
}

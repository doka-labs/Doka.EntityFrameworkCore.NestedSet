namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>A numeric-key baseline verifying compiled metadata does not require string-specific paths.</summary>
public sealed class CompiledNumber : INestedSetNode<int, Guid>
{
    /// <summary>Gets or initializes the numeric hierarchy scope.</summary>
    public int Scope { get; init; }

    /// <summary>Gets or initializes the direct parent key.</summary>
    public int? ParentId { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    /// <inheritdoc />
    public int Id { get; init; }

    /// <inheritdoc />
    public long Left { get; init; }

    /// <inheritdoc />
    public long Right { get; init; }

    /// <inheritdoc />
    public int Depth { get; init; }

    /// <inheritdoc />
    public long Position { get; init; }
}

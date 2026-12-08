namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Stores independent Scope and TreeId strings without adding a parent domain entity.</summary>
public sealed class UnicodeIdentityCompiledNode : INestedSetNode<int, string>
{
    /// <summary>Gets or initializes the independent application partition.</summary>
    public string Scope { get; init; } = string.Empty;

    /// <summary>Gets or initializes the optional direct parent identifier.</summary>
    public int? ParentId { get; init; }

    /// <inheritdoc />
    public int Id { get; init; }

    /// <inheritdoc />
    public string TreeId { get; init; } = string.Empty;

    /// <inheritdoc />
    public long Left { get; init; }

    /// <inheritdoc />
    public long Right { get; init; }

    /// <inheritdoc />
    public int Depth { get; init; }

    /// <inheritdoc />
    public long Position { get; init; }
}

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Provides a hierarchy node for generated-model execution.</summary>
public sealed class TreeRegistryCompiledNode : INestedSetNode<int, Guid>
{
    /// <summary>Gets or initializes the optional direct parent identifier.</summary>
    public int? ParentId { get; init; }

    /// <inheritdoc />
    public int Id { get; init; }

    /// <inheritdoc />
    public Guid TreeId { get; init; }

    /// <inheritdoc />
    public long Left { get; init; }

    /// <inheritdoc />
    public long Right { get; init; }

    /// <inheritdoc />
    public int Depth { get; init; }

    /// <inheritdoc />
    public long Position { get; init; }
}

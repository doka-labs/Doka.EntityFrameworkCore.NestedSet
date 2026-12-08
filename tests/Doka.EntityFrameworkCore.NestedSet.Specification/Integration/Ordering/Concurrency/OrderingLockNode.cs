namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Stores an ordered hierarchy independent of another closed hierarchy type.</summary>
/// <typeparam name="TScope">The scope-key type shared with an application-owned anchor.</typeparam>
/// <typeparam name="THierarchy">The marker separating independent EF entity types.</typeparam>
internal sealed class OrderingLockNode<TScope, THierarchy> : IScopedNestedSetNode<int, Guid, TScope>
    where TScope : notnull
{
    /// <summary>Gets or initializes the optional direct parent.</summary>
    public int? ParentId { get; init; }

    /// <summary>Gets or sets the domain value determining sibling order.</summary>
    public string Name { get; set; } = "";

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    /// <inheritdoc />
    public int Id { get; init; }

    /// <summary>Gets or initializes the persisted scope value, which may be a database-equal alias.</summary>
    public required TScope Scope { get; init; }

    /// <inheritdoc />
    public long Left { get; init; }

    /// <inheritdoc />
    public long Right { get; init; }

    /// <inheritdoc />
    public int Depth { get; init; }

    /// <inheritdoc />
    public long Position { get; init; }
}

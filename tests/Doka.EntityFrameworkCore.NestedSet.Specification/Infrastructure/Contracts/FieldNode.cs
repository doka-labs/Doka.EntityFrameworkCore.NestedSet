namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Exposes decorated structural getters to reveal incorrect reflection-based reads.</summary>
public sealed class FieldNode : IScopedNestedSetNode<int, Guid, int>
{
    /// <summary>Gets or initializes the isolated hierarchy scope.</summary>
    public int Tree { get; init; }

    /// <summary>Gets or initializes the parent key, or null for a root.</summary>
    public int? ParentId { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    int IScopedNestedSetNode<int, Guid, int>.Scope => Tree;

    /// <inheritdoc />
    public int Id { get; init; }

    /// <summary>Gets a decorated left boundary or initializes the raw value stored by EF.</summary>
    /// <remarks>The offset reveals readers that bypass the configured field-access mapping.</remarks>
    public long Left
    {
        get => _left + 1000;
        init => _left = value;
    }

    /// <summary>Gets a decorated right boundary or initializes the raw value stored by EF.</summary>
    /// <remarks>The offset reveals readers that bypass the configured field-access mapping.</remarks>
    public long Right
    {
        get => _right + 1000;
        init => _right = value;
    }

    /// <summary>Gets a decorated depth or initializes the raw value stored by EF.</summary>
    /// <remarks>The offset reveals readers that bypass the configured field-access mapping.</remarks>
    public int Depth
    {
        get => _depth + 1000;
        init => _depth = value;
    }

    /// <inheritdoc />
    public long Position { get; init; }

    // WHY: FieldContext maps these exact names with HasField and field access, so EF stores the raw values while the
    // decorated getters expose readers that bypass the mapping; field-keyword backing fields have compiler names.
    // ReSharper disable ReplaceWithFieldKeyword
    private readonly int _depth;
    private readonly long _left;
    private readonly long _right;

    // ReSharper restore ReplaceWithFieldKeyword
}

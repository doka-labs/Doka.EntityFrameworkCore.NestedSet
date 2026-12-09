namespace Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

/// <summary>Provides the small, explicitly bounded hierarchy used by native Unicode identity checks.</summary>
/// <typeparam name="TIdentity">The model type of both registry identity roles.</typeparam>
internal sealed class UnicodeIdentityNode<TIdentity>
    where TIdentity : notnull
{
    /// <summary>Gets or initializes the independent assigned node identity.</summary>
    internal int Id { get; init; }

    /// <summary>Gets or initializes the optional application partition.</summary>
    internal TIdentity Scope { get; init; } = default!;

    /// <summary>Gets or initializes the stable tree identity.</summary>
    internal TIdentity TreeId { get; init; } = default!;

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

    /// <summary>Gets or sets an ordinary payload changed through the coordinated save boundary.</summary>
    internal string Name { get; set; } = "Initial";
}

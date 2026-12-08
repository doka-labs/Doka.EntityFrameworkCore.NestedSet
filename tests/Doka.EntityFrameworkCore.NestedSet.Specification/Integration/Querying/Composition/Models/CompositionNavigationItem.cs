namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Stores ordinary application rows related to one scoped hierarchy principal.</summary>
internal sealed class CompositionNavigationItem
{
    /// <summary>Gets or initializes the scope shared with the related principal.</summary>
    internal Guid Scope { get; init; }

    /// <summary>Gets or initializes the scope-local application-row identity.</summary>
    internal int Id { get; init; }

    /// <summary>Gets or initializes the scope-local hierarchy principal key.</summary>
    internal int NodeId { get; init; }

    /// <summary>Gets or initializes the ordinary collection payload.</summary>
    internal string Label { get; init; } = string.Empty;
}

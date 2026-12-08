namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Stores an owned collection row whose identifier is unique only within its principal.</summary>
internal sealed class CompositionNavigationTag
{
    /// <summary>Gets or initializes the owner-local collection identity.</summary>
    internal int Id { get; init; }

    /// <summary>Gets or initializes the owned collection payload.</summary>
    internal string Value { get; init; } = string.Empty;
}

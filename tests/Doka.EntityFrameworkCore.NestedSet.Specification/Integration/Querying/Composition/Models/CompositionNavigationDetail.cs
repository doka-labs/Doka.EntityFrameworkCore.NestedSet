namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Stores an owned reference in its hierarchy principal's table.</summary>
internal sealed class CompositionNavigationDetail
{
    /// <summary>Gets or initializes the reference payload that must survive subtree projection.</summary>
    internal string Caption { get; init; } = string.Empty;
}

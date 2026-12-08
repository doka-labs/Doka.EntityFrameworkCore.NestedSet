namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Keeps every structural role in the tracker while exposing deliberately unrelated CLR names.</summary>
internal sealed class CompositionShadowNode
{
    /// <summary>Gets or initializes application payload independent of the structural mapping.</summary>
    internal string Label { get; init; } = string.Empty;

    /// <summary>Gets a misleading conventional name that must never replace the mapped shadow boundary.</summary>
    internal long Left { get; init; } = -100;

    /// <summary>Gets a misleading conventional name that must never replace the mapped shadow boundary.</summary>
    internal long Right { get; init; } = -99;

    /// <summary>Gets a misleading conventional name that must never replace the mapped shadow depth.</summary>
    internal int Depth { get; init; } = -10;
}

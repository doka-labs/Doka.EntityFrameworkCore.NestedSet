namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Represents the third independently stored measurement source.</summary>
internal sealed class CompositionInputThree
{
    /// <summary>Gets or initializes the source row's application scope.</summary>
    internal Guid Scope { get; init; }

    /// <summary>Gets or initializes the measured node key.</summary>
    internal int NodeId { get; init; }

    /// <summary>Gets or initializes the measurement date used to evaluate each direct edge.</summary>
    internal DateOnly Date { get; init; }

    /// <summary>Gets or initializes the additive measurement.</summary>
    internal int Amount { get; init; }
}

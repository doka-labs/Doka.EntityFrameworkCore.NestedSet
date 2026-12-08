namespace Doka.EntityFrameworkCore.NestedSet.Benchmarks;

/// <summary>Retains the original grouped source identity, contribution multiplicity and payload checksum.</summary>

// WHY: The members define the projection of the constructed query; the benchmarks never read its rows.
// ReSharper disable NotAccessedPositionalProperty.Global
internal sealed record NativeCompositionTotal(
    int Anchor,
    long Contributions,
    long Sum
);

// ReSharper restore NotAccessedPositionalProperty.Global

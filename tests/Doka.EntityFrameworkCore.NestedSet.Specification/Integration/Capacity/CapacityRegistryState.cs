namespace Doka.EntityFrameworkCore.NestedSet.Tests;

// WHY: Tests compare these values by record equality, so every member is compared state even where
// no test reads it by name.
// ReSharper disable NotAccessedPositionalProperty.Global
/// <summary>Retains only the registry values that an atomic operation can mutate.</summary>
internal sealed record CapacityRegistryState(
    long Revision,
    byte Lifecycle
);

// ReSharper restore NotAccessedPositionalProperty.Global

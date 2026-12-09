namespace Doka.EntityFrameworkCore.NestedSet.Tests.PostgreSql;

/// <summary>
/// Prevents diagnostic listeners from contaminating this provider's functional scale and lifetime scenarios.
/// </summary>

// WHY: Collection definitions must live in the executable assembly to preserve resource isolation. xUnit v3
// propagates the collection trait to each of its tests, so the provider script's scale lane selects exactly these
// serial scenarios and its functional lane excludes them.
[Trait("Lane", "Scale")]
[CollectionDefinition("Scale scenarios", DisableParallelization = true)]
public sealed class ScaleScenarioIsolation;

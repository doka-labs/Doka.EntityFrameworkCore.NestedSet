namespace Doka.EntityFrameworkCore.NestedSet.Tests.SqlServer;

/// <summary>Shares isolated model-compatibility resources within this provider collection.</summary>
[CollectionDefinition("Model compatibility")]
public sealed class ModelCompatibilityTestsDefinition :
    ICollectionFixture<ProviderFixture<ModelCompatibilityDatabase, SqlServerEngine>>;

/// <summary>Shares one lazily started engine and its serial use across the ancestor-index migration suites.</summary>
[CollectionDefinition("Ancestor index migrations")]
public sealed class AncestorIndexMigrationsDefinition :
    ICollectionFixture<ProviderFixture<MigrationFixture, SqlServerEngine>>;

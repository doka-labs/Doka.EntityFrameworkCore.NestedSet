namespace Doka.EntityFrameworkCore.NestedSet.Tests.PostgreSql;

/// <summary>Shares one isolated model-compatibility database within this provider assembly.</summary>
[CollectionDefinition("Model compatibility")]
public sealed class
    ModelCompatibilityTestsDefinition : ICollectionFixture<
    ProviderFixture<ModelCompatibilityDatabase, PostgreSqlEngine>>;

/// <summary>Shares one lazily started engine and its serial use across the ancestor-index migration suites.</summary>
[CollectionDefinition("Ancestor index migrations")]
public sealed class AncestorIndexMigrationsDefinition :
    ICollectionFixture<ProviderFixture<MigrationFixture, PostgreSqlEngine>>;

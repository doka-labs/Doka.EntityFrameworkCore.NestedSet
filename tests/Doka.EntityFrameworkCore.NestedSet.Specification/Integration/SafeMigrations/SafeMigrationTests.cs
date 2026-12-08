namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Exercises optional SafeMigrations adapters against real generated nested-set migration code.</summary>
public abstract partial class SafeMigrationTests : SafeMigrationTestBase
{
    /// <summary>Creates the suite with lazily started server containers and isolated databases.</summary>
    /// <param name="fixture">The ordinary migration suite's provider-neutral container fixture.</param>
    protected SafeMigrationTests(
        IProviderFixture<MigrationFixture> fixture
    ) : base(fixture) { }
}

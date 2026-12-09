using Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

namespace Doka.EntityFrameworkCore.NestedSet.Tests.MariaDb;

/// <summary>Qualifies native selected-ancestor work on the pinned MariaDB engine.</summary>
public sealed class AncestorIndexWorkTests : AncestorIndexWorkTestBase,
    IClassFixture<ProviderFixture<ModelCompatibilityDatabase, MariaDbEngine>>
{
    /// <summary>Uses the MariaDB-owned model database and native evidence sink.</summary>
    /// <param name="fixture">The exact MariaDB model fixture.</param>
    /// <param name="output">The sink retaining actual native tuple work.</param>
    public AncestorIndexWorkTests(
        ProviderFixture<ModelCompatibilityDatabase, MariaDbEngine> fixture,
        ITestOutputHelper output
    ) : base(fixture, output) { }
}

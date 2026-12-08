using Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

namespace Doka.EntityFrameworkCore.NestedSet.Tests.MariaDb;

/// <summary>Runs the native readback attribution cases on this engine.</summary>
[Collection("Ancestor index migrations")]
public sealed class AncestorIndexReadbackTests : AncestorIndexReadbackTestBase
{
    /// <summary>Uses the provider assembly's isolated fixtures and test output.</summary>
    /// <param name="fixture">The fixture owned by this suite or its test collection.</param>
    /// <param name="output">The retained diagnostic output of this suite.</param>
    public AncestorIndexReadbackTests(
        ProviderFixture<MigrationFixture, MariaDbEngine> fixture,
        ITestOutputHelper output
    ) : base(fixture, output) { }
}

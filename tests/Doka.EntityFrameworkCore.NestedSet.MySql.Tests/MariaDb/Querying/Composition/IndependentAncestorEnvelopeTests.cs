using Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

namespace Doka.EntityFrameworkCore.NestedSet.Tests.MariaDb;

/// <summary>Checks unindexed ancestor envelopes against actual MariaDB data and consumer compositions.</summary>
public sealed class IndependentAncestorEnvelopeTests : IndependentAncestorEnvelopeTestBase,
    IClassFixture<ProviderFixture<ModelCompatibilityDatabase, MariaDbEngine>>
{
    /// <summary>Uses the existing MariaDB class-owned model database.</summary>
    /// <param name="fixture">The exact provider fixture.</param>
    public IndependentAncestorEnvelopeTests(
        ProviderFixture<ModelCompatibilityDatabase, MariaDbEngine> fixture
    ) : base(fixture) { }
}

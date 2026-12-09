namespace Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

/// <summary>Checks unindexed ancestor envelopes against actual MySQL data and consumer compositions.</summary>
public sealed class IndependentAncestorEnvelopeTests : IndependentAncestorEnvelopeTestBase,
    IClassFixture<ProviderFixture<ModelCompatibilityDatabase, MySqlEngine>>
{
    /// <summary>Uses the existing MySQL class-owned model database.</summary>
    /// <param name="fixture">The exact provider fixture.</param>
    public IndependentAncestorEnvelopeTests(
        ProviderFixture<ModelCompatibilityDatabase, MySqlEngine> fixture
    ) : base(fixture) { }
}

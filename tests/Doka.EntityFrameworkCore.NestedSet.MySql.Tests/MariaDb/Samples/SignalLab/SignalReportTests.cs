namespace Doka.EntityFrameworkCore.NestedSet.Tests.MariaDb;

/// <summary>Runs the shared actual signal sample contracts on MariaDb.</summary>
public sealed class SignalReportTests : Specifications.SignalReportTests,
    IClassFixture<ProviderFixture<ModelCompatibilityDatabase, MariaDbEngine>>
{
    /// <summary>Uses the provider's class-owned model database.</summary>
    /// <param name="fixture">The MariaDb fixture owning the sample test database.</param>
    public SignalReportTests(
        ProviderFixture<ModelCompatibilityDatabase, MariaDbEngine> fixture
    ) : base(fixture) { }
}

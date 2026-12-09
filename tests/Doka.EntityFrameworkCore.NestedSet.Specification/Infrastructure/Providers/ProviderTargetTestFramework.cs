namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Discovers only the suites of the MySQL provider engine that the current run targets.</summary>
/// <remarks>
/// WHY: The MySQL provider project owns the MySQL and the MariaDB suites, but one run tests one server target,
/// selected by the engine environment variable and MariaDB by default. Suites of the other engine are not
/// discovered, so a run neither starts a second server nor reports skipped tests.
/// </remarks>
public sealed class ProviderTargetTestFramework : XunitTestFramework
{
    private readonly string? _configFileName;

    /// <summary>Creates the framework without a test configuration file.</summary>
    [UsedImplicitly]
    public ProviderTargetTestFramework() { }

    /// <summary>Creates the framework with an optional test configuration file.</summary>
    /// <param name="configFileName">The optional test configuration file.</param>
    [UsedImplicitly]
    public ProviderTargetTestFramework(
        string? configFileName
    ) : base(configFileName)
    {
        _configFileName = configFileName;
    }

    /// <inheritdoc />
    protected override ITestFrameworkDiscoverer CreateDiscoverer(
        Assembly assembly
    ) => new TargetDiscoverer(new XunitTestAssembly(assembly, _configFileName));

    /// <summary>Skips test classes whose fixture binds another engine than the selected target.</summary>
    private sealed class TargetDiscoverer : XunitTestFrameworkDiscoverer
    {
        /// <summary>Discovers the tests of one assembly.</summary>
        /// <param name="testAssembly">The test assembly.</param>
        public TargetDiscoverer(
            IXunitTestAssembly testAssembly
        ) : base(testAssembly) { }

        /// <inheritdoc />
        protected override ValueTask<bool> FindTestsForType(
            IXunitTestClass testClass,
            ITestFrameworkDiscoveryOptions discoveryOptions,
            Func<ITestCase, ValueTask<bool>> discoveryCallback
        ) => EngineTestSelection.IsSelectedTarget(testClass.Class, DatabaseTestTargets.SelectedMySqlEngine)
            ? base.FindTestsForType(testClass, discoveryOptions, discoveryCallback)
            : new ValueTask<bool>(true);
    }
}

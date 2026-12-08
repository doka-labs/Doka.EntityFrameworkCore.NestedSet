namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public sealed partial class ComplexTopologyGraphRecoveryTests
{
    /// <summary>Distinguishes the intended callback failure from capture or restoration errors.</summary>
    private sealed class TopologyCallbackFailure : Exception;
}

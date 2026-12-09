using static Doka.EntityFrameworkCore.NestedSet.Tests.ComplexTopologyRollbackModel;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public sealed partial class ComplexTopologyRollbackTests
{
    /// <summary>Uses the same complex shape on an actual required table-sharing peer.</summary>
    private sealed class SharedTopologyContext : TopologyContext
    {
        /// <inheritdoc />
        protected override bool Sharing => true;
    }
}

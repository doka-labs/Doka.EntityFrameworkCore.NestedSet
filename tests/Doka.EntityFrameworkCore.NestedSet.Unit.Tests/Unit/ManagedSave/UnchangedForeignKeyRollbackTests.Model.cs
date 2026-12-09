using static Doka.EntityFrameworkCore.NestedSet.Tests.UnchangedForeignKeyRollbackModel;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public sealed partial class UnchangedForeignKeyRollbackTests
{
    /// <summary>Exercises two composite FKs sharing ordinary scope payload.</summary>
    private sealed class CompositeRollbackContext : RollbackContext
    {
        /// <inheritdoc />
        protected override bool CompositeOwner => true;
    }

    /// <summary>Allows a distinct tracked victim at a hybrid tuple during one-to-one relationship repair.</summary>
    private sealed class UniqueRollbackContext : RollbackContext
    {
        /// <inheritdoc />
        protected override bool CompositeOwner => true;

        /// <inheritdoc />
        protected override bool UniqueOwner => true;
    }

    /// <summary>Preserves the actual temporary-key sidecar of a newly Added ordinary principal.</summary>
    private sealed class GeneratedRollbackContext : RollbackContext
    {
        /// <inheritdoc />
        protected override bool GeneratedOwner => true;
    }
}

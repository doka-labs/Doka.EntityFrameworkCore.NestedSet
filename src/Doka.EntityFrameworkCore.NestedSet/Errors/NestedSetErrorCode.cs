namespace Doka.EntityFrameworkCore.NestedSet;

/// <summary>Identifies a rejected hierarchy operation without parsing its human-readable message.</summary>
[PublicAPI]
public enum NestedSetErrorCode
{
    /// <summary>The operation was rejected without a more specific classification.</summary>
    /// <remarks>
    /// Raised when an operation contradicts a hierarchy rule that has no more specific code, for example a second
    /// root in one tree, a sibling of a root, deleting a root with DeleteAsync, setting Parent to null without
    /// DetachAsTreeAsync, or a sibling placement across trees. Correct the request as the exception message describes;
    /// a retry of the same request fails again.
    /// </remarks>
    OperationRejected = 0,

    /// <summary>A required node does not exist in the selected scope.</summary>
    /// <remarks>
    /// Raised when a node, a requested Parent, or a placement anchor does not resolve to exactly one row in the
    /// selected Scope, for example after another writer deleted it. Read the current hierarchy and repeat the request
    /// with existing nodes.
    /// </remarks>
    NodeNotFound = 1,

    /// <summary>The requested parent relationship would create a cycle.</summary>
    /// <remarks>
    /// Raised when a move places a node relative to itself or into its own subtree, or when Parent changes in one save
    /// form a cycle. Choose a destination outside the moved subtree.
    /// </remarks>
    CycleDetected = 2,

    /// <summary>Persisted coordinates or adjacency violate the hierarchy invariants.</summary>
    /// <remarks>
    /// Raised when stored Parent, bounds, depth, or position values violate the invariants, typically after a writer
    /// outside the library, a partial migration, or a restore. Stop the other writers, keep the evidence, and validate
    /// and repair the tree before further writes.
    /// </remarks>
    InvalidStructure = 3,

    /// <summary>The change tracker or save integration is incompatible with the requested operation.</summary>
    /// <remarks>
    /// Raised when a Parent or ordering change is saved without the coordinated save, a hierarchy node is added or
    /// removed through DbSet instead of the facade, a synchronous save has hierarchy work, or a change was not recorded
    /// while automatic change detection was off. Save through SaveNestedSetChangesAsync or a NestedSetDbContext and
    /// change hierarchy membership through the facade.
    /// </remarks>
    InvalidContext = 4,

    /// <summary>Transaction, retry, isolation, or savepoint requirements are not met.</summary>
    /// <remarks>
    /// Raised before any hierarchy SQL when the caller's transaction cannot host a savepoint or a repeatable unit,
    /// for example with a retrying execution strategy and a transaction outside its delegate, SQL Server with Multiple
    /// Active Result Sets or XACT_ABORT ON, or an unaccepted isolation level. Adjust the transaction setup and run the
    /// operation again.
    /// </remarks>
    InvalidTransaction = 5,

    /// <summary>An explicit placement conflicts with a strict sibling-ordering rule.</summary>
    /// <remarks>
    /// Raised by a before or after placement when the hierarchy has a configured order in Strict mode. Insert or move
    /// without an explicit sibling, or configure NestedSetOrderMode.AllowManualPlacement.
    /// </remarks>
    ManualPlacementNotAllowed = 6,

    /// <summary>The imported branches contain invalid or repeated entities.</summary>
    /// <remarks>
    /// Raised when imported entities are tracked, occur more than once, share an assigned key, have populated non-owned
    /// navigations, or when roots share a TreeId in one Scope, or save callbacks change the import. Correct the
    /// imported graph; nothing of the import is persisted.
    /// </remarks>
    InvalidImport = 8,

    /// <summary>The infrastructure lock write did not report the required affected-row count.</summary>
    /// <remarks>
    /// Raised when the registry row of the tree does not report the expected lock write. Collect the lock evidence and
    /// retry the complete unit of work from a new context.
    /// </remarks>
    LockAcquisitionFailed = 9,

    /// <summary>The selected tree has no active registry row in the bound scope.</summary>
    /// <remarks>
    /// Raised when the selected tree has no active registry row in the bound Scope, or its registry row cannot be
    /// reserved and locked. Check the TreeId and Scope, for example whether the tree was deleted.
    /// </remarks>
    TreeNotFound = 10,

    /// <summary>The requested TreeId is active already or is reserved by a tombstone.</summary>
    /// <remarks>
    /// Raised when a new tree uses a TreeId that is active or reserved by the tombstone of a deleted tree. Use a new
    /// TreeId, or purge the tombstone deliberately before reusing it.
    /// </remarks>
    TreeIdUnavailable = 11,

    /// <summary>The administrative purge selected an active TreeId instead of a tombstone.</summary>
    /// <remarks>
    /// Raised when an administrative purge selects a TreeId that is still active. Purge only identities of deleted
    /// trees.
    /// </remarks>
    TreeIdNotTombstoned = 12,

    /// <summary>An anchor changed its tree identity between resolution and the protected mutation.</summary>
    /// <remarks>
    /// Raised when another writer moved the anchor into another tree after the operation resolved it and before it
    /// held the lock. Read the anchor again in a new context and repeat the operation with its current tree.
    /// </remarks>
    ConcurrentTreeIdentity = 13,
}

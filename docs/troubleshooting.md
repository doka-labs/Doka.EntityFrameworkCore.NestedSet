# Troubleshooting

Each section covers one failure whose cause lies in configuration, environment
or operation. The codes are values of `NestedSetException.Code`, described in
the [API reference](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/)
under `NestedSetErrorCode`; the telemetry tag `error.type` carries the same
classification. Codes that describe the data of one request, such as
`NodeNotFound`, `CycleDetected` or `InvalidImport`, are answers to that
request and are not listed here. [Diagnostics and observability](diagnostics.md)
describes the activities and metrics.

## Registration fails for the loaded EF Core version

**Symptom.** Building the first context throws an `InvalidOperationException`
that names the EF Core version and a missing member.

**Cause.** The application resolved an EF Core version whose internal shape
differs from the one the engine was built and tested against, typically
because a direct EF Core reference overrides the range of the packages.

**Fix.**

1. Restore and inspect the resolved package graph of the application.
2. Align EF Core and the provider with the ranges in
   [Support and qualification](support-and-qualification.md#product-baseline).
3. Do not suppress NuGet warning NU1608 to mix versions of the NestedSet
   packages; update all six together.

## The transaction is not usable for a hierarchy write

**Symptom.** A mutation or coordinated save throws `NestedSetException` with
the code [`InvalidTransaction`](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/api/Doka.EntityFrameworkCore.NestedSet.NestedSetErrorCode.html#Doka_EntityFrameworkCore_NestedSet_NestedSetErrorCode_InvalidTransaction) before any hierarchy SQL.

**Cause.** The caller's transaction cannot host a savepoint or a repeatable
unit: a retrying execution strategy with a transaction outside its delegate,
SQL Server with Multiple Active Result Sets enabled, SQL Server with
`SET XACT_ABORT ON`, or an isolation level the operation does not accept.

**Fix.**

1. With a retrying execution strategy, create the context and the transaction
   inside its delegate, as
   [Retrying execution strategies](transactions-and-locking.md#retrying-execution-strategies)
   shows.
2. On SQL Server, remove `MultipleActiveResultSets=True` from the connection
   string and run `SET XACT_ABORT OFF` in a caller transaction.
3. Run the operation again.

## The context or save path cannot coordinate the change

**Symptom.** `SaveChanges`, `SaveChangesAsync` or a facade operation throws
`NestedSetException` with the code [`InvalidContext`](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/api/Doka.EntityFrameworkCore.NestedSet.NestedSetErrorCode.html#Doka_EntityFrameworkCore_NestedSet_NestedSetErrorCode_InvalidContext).

**Cause.** A Parent or ordering change was saved without the coordinated
save, a hierarchy node was added or removed through `DbSet` instead of the
facade, a synchronous save had hierarchy work, or a tracked change was not
recorded while automatic change detection was off.

**Fix.**

1. Save through `SaveNestedSetChangesAsync` or derive from
   `NestedSetDbContext`; see
   [SaveChanges integration](configuration.md#savechanges-integration).
2. Insert and delete hierarchy nodes through the facade; see
   [Queries and mutations](guides/queries-and-mutations.md).
3. With `AutoDetectChangesEnabled = false`, mark the changes explicitly; see
   [Manual change detection](configuration.md#manual-change-detection).

## The tree lock was not acquired

**Symptom.** An operation throws `NestedSetException` with the code
[`LockAcquisitionFailed`](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/api/Doka.EntityFrameworkCore.NestedSet.NestedSetErrorCode.html#Doka_EntityFrameworkCore_NestedSet_NestedSetErrorCode_LockAcquisitionFailed), or a provider lock timeout or deadlock error.

**Cause.** The registry row of the tree did not report the expected lock
write, another writer held the tree beyond the timeout, or writers acquired
application and hierarchy locks in opposite orders.

**Fix.**

1. Collect the lock wait metric `nestedset.lock.wait.duration` and the
   provider lock evidence.
2. Follow
   [Lock contention and deadlocks](runbooks/deployment-and-recovery.md#lock-contention-and-deadlocks).
3. Retry the complete unit of work from a new context.

## The tree changed between resolution and the write

**Symptom.** An operation throws `NestedSetException` with the code
[`ConcurrentTreeIdentity`](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/api/Doka.EntityFrameworkCore.NestedSet.NestedSetErrorCode.html#Doka_EntityFrameworkCore_NestedSet_NestedSetErrorCode_ConcurrentTreeIdentity).

**Cause.** A concurrent writer moved the anchor node into another tree after
the operation resolved it and before it held the lock.

**Fix.**

1. Read the anchor again in a new context.
2. Repeat the operation with the current tree; do not reuse the earlier
   TreeId.

## The stored structure is invalid

**Symptom.** An operation throws `NestedSetException` with the code
[`InvalidStructure`](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/api/Doka.EntityFrameworkCore.NestedSet.NestedSetErrorCode.html#Doka_EntityFrameworkCore_NestedSet_NestedSetErrorCode_InvalidStructure), or validation reports issues.

**Cause.** A writer outside the library, a partial migration or a restore
changed Parent, bounds, depth or position.

**Fix.**

1. Stop the other writers and keep the evidence.
2. Follow [Structural corruption](runbooks/deployment-and-recovery.md#structural-corruption).

## A TreeId is not available for a new tree

**Symptom.** Creating a tree throws `NestedSetException` with the code
[`TreeIdUnavailable`](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/api/Doka.EntityFrameworkCore.NestedSet.NestedSetErrorCode.html#Doka_EntityFrameworkCore_NestedSet_NestedSetErrorCode_TreeIdUnavailable).

**Cause.** The TreeId is active, or it belongs to a deleted tree and stays
reserved.

**Fix.**

1. Use a new TreeId for a new tree.
2. To reuse a deleted identity deliberately, purge it first with
   [Registry growth and controlled TreeId purge](runbooks/deployment-and-recovery.md#registry-growth-and-controlled-treeid-purge).

## A TreeId purge is rejected

**Symptom.** A purge throws `NestedSetException` with the code
[`TreeIdNotTombstoned`](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/api/Doka.EntityFrameworkCore.NestedSet.NestedSetErrorCode.html#Doka_EntityFrameworkCore_NestedSet_NestedSetErrorCode_TreeIdNotTombstoned).

**Cause.** The purge selected a TreeId that is still active, not the
tombstone of a deleted tree.

**Fix.**

1. Check that the tree was deleted and that the selected TreeId is its
   tombstone.
2. Follow
   [Registry growth and controlled TreeId purge](runbooks/deployment-and-recovery.md#registry-growth-and-controlled-treeid-purge).

## Manual placement is rejected

**Symptom.** A before or after placement throws `NestedSetException` with
the code [`ManualPlacementNotAllowed`](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/api/Doka.EntityFrameworkCore.NestedSet.NestedSetErrorCode.html#Doka_EntityFrameworkCore_NestedSet_NestedSetErrorCode_ManualPlacementNotAllowed).

**Cause.** The hierarchy has a configured order in `Strict` mode, which
decides every sibling position itself.

**Fix.**

1. Insert or move without an explicit sibling, or
2. configure `NestedSetOrderMode.AllowManualPlacement`; see
   [Sibling ordering](ordering.md).

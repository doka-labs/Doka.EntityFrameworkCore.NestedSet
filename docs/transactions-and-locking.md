# Transactions and locking

Nested-set writes change row ranges. Every mutation therefore combines one
atomic database boundary with a lock on each complete tree identity it can
modify.

## Tree-local serialization

The complete identity is `TreeId` for an unscoped hierarchy and
`(Scope, TreeId)` for a scoped hierarchy. Each configured hierarchy owns a
typed registry table whose identity columns copy the node mapping's store type,
converter, facets, and collation.

```mermaid
flowchart LR
    accTitle: Registry locks
    accDescr: Two writers of Scope A tree 1 wait for the same registry row, while writers of other trees lock their own rows independently.
    A1[Writer: Scope A / Tree 1] --> L1[Registry row A / 1]
    A2[Second writer: Scope A / Tree 1] -. waits .-> L1
    B1[Writer: Scope A / Tree 2] --> L2[Registry row A / 2]
    C1[Writer: Scope B / Tree 1] --> L3[Registry row B / 1]
```

Writers for one tree serialize. Writers for distinct trees do not share a
library-level global lock. SQLite still serializes writers according to its
database-level locking rules.

Distinct registry rows do not guarantee that every domain-table INSERT can
finish while another transaction remains open. On MariaDB, duplicate-key and
foreign-key checks can retain index-record locks even at `READ COMMITTED`;
reusing a recently deleted node key can therefore make otherwise independent
trees wait on the entity table's unique index until MVCC can purge the old
record. Treat that as database-level contention, keep caller transactions
short, and retry the complete operation from a new application transaction
after a lock timeout. See the
[MariaDB InnoDB lock modes](https://mariadb.com/docs/server/server-usage/storage-engines/innodb/innodb-lock-modes)
and [MariaDB InnoDB purge](https://mariadb.com/docs/server/server-usage/storage-engines/innodb/innodb-purge).

The registry also stores Revision and Lifecycle. A deleted or merged tree is
tombstoned, so its TreeId is not silently reused. Applications never create,
update, or delete registry rows directly.

`PurgeTreeIdAsync` is the sole supported registry-row removal path. It uses the
same transaction and exact-tree lock protocol, accepts only a tombstone, and
verifies that no hidden or visible nodes remain before deleting the row.

## Registry cardinality and read-only diagnostics

One registry row represents one complete tree identity in that configured
hierarchy: `TreeId`, or `(Scope, TreeId)` when scoped. It does not represent a
node, save, lock attempt or mutation log entry. Creating a new root/tree reserves
one identity; forest import reserves each distinct new tree. Structural work on
an existing tree updates that same row's `Revision` rather than inserting a row
for each operation. Transaction rollback also rolls back its registry changes.

`Lifecycle = 0` means active and `Lifecycle = 1` means tombstoned. Deleting or
merging away a tree retains its tombstone indefinitely to prevent accidental
TreeId reuse. There is no automatic expiry or cleanup. Only explicit
`PurgeTreeIdAsync` can remove an empty tombstone under the normal locks and
transaction. `Revision` is a structural counter, not a timestamp or retention
age; it cannot identify tombstones that are safe to delete.

Registry cardinality alone establishes neither healthy usage nor a leak. Split
active from tombstoned identities, then compare active identities with the
complete mapped node source and the application's tree-creation policy. A
consumer that deliberately creates many distinct TreeIds needs correspondingly
many registry rows. No particular production count or distribution is established
by this guide, and these diagnostics authorize no data cleanup or naming change.

The following MariaDB statements are read-only. A hierarchy configured with
[`HasTreeRegistryTable`](guides/migrations.md#explicit-registry-table-name) uses that
name instead of the generated one. Otherwise, first locate the registry table
in the selected database and confirm its primary key from model/migration
metadata. `TABLE_ROWS` is an estimate for InnoDB; the later queries count actual
rows. MariaDB documents the [TABLES metadata](https://mariadb.com/docs/server/reference/system-tables/information-schema/information-schema-tables/information-schema-tables-table)
and the [LIKE escape syntax](https://mariadb.com/docs/server/reference/sql-functions/string-functions/like).

```sql
SELECT TABLE_SCHEMA, TABLE_NAME, TABLE_ROWS AS EstimatedRows
FROM information_schema.TABLES
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_TYPE = 'BASE TABLE'
  AND TABLE_NAME LIKE 'DokaNestedSetTrees!_%' ESCAPE '!'
ORDER BY TABLE_NAME;

SELECT INDEX_NAME, SEQ_IN_INDEX, COLUMN_NAME
FROM information_schema.STATISTICS
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_NAME = 'DokaNestedSetTrees_REPLACE_HASH'
  AND INDEX_NAME = 'PRIMARY'
ORDER BY SEQ_IN_INDEX;

SELECT Lifecycle, COUNT(*) AS ExactRegistryRows,
       MIN(Revision) AS MinimumRevision, MAX(Revision) AS MaximumRevision
FROM `DokaNestedSetTrees_REPLACE_HASH`
GROUP BY Lifecycle
ORDER BY Lifecycle;
```

Replace every placeholder below with the exact physical table/column name from
the mapped hierarchy. Use the complete persisted node source, without tenant,
soft-delete or other application visibility filters. These examples assume one
physical node table for one configured hierarchy. For a shared inheritance table,
include its exact mapped discriminator selection; for multiple physical node
tables, supply their complete mapped union. Do not combine different hierarchies
merely because their CLR entities have similar names. Each comparison is one
statement; use an application-owned consistent read transaction when several
observations must describe the same point while writers are active.

Unscoped hierarchy:

```sql
WITH node_identities AS (
    SELECT `YourTreeIdColumn` AS TreeId, COUNT(*) AS NodeCount
    FROM `YourNodeTable`
    GROUP BY `YourTreeIdColumn`
)
SELECT 'registry' AS Population, r.Lifecycle,
       COUNT(*) AS Identities,
       COUNT(n.TreeId) AS IdentitiesWithNodes,
       COUNT(*) - COUNT(n.TreeId) AS IdentitiesWithoutNodes,
       COALESCE(SUM(n.NodeCount), 0) AS Nodes
FROM `DokaNestedSetTrees_REPLACE_HASH` AS r
LEFT JOIN node_identities AS n ON n.TreeId = r.TreeId
GROUP BY r.Lifecycle
UNION ALL
SELECT 'missing_registry', NULL, COUNT(*), COUNT(*), 0,
       COALESCE(SUM(n.NodeCount), 0)
FROM node_identities AS n
WHERE NOT EXISTS (
    SELECT 1
    FROM `DokaNestedSetTrees_REPLACE_HASH` AS r
    WHERE r.TreeId = n.TreeId
);
```

Scoped hierarchy:

```sql
WITH node_identities AS (
    SELECT `YourScopeColumn` AS Scope, `YourTreeIdColumn` AS TreeId,
           COUNT(*) AS NodeCount
    FROM `YourNodeTable`
    GROUP BY `YourScopeColumn`, `YourTreeIdColumn`
)
SELECT 'registry' AS Population, r.Lifecycle,
       COUNT(*) AS Identities,
       COUNT(n.TreeId) AS IdentitiesWithNodes,
       COUNT(*) - COUNT(n.TreeId) AS IdentitiesWithoutNodes,
       COALESCE(SUM(n.NodeCount), 0) AS Nodes
FROM `DokaNestedSetTrees_REPLACE_HASH` AS r
LEFT JOIN node_identities AS n ON n.Scope = r.Scope AND n.TreeId = r.TreeId
GROUP BY r.Lifecycle
UNION ALL
SELECT 'missing_registry', NULL, COUNT(*), COUNT(*), 0,
       COALESCE(SUM(n.NodeCount), 0)
FROM node_identities AS n
WHERE NOT EXISTS (
    SELECT 1
    FROM `DokaNestedSetTrees_REPLACE_HASH` AS r
    WHERE r.Scope = n.Scope AND r.TreeId = n.TreeId
);
```

`registry` rows group actual reservations by every observed lifecycle value,
including unsupported values. `missing_registry` counts persisted node identities
and nodes without a registry match; it is not another lifecycle. The output
contains aggregates rather than node identities or Scope values. Tombstones
without nodes demonstrate retained reservations; tombstones with nodes, active
identities without nodes or missing registry identities require review of the
mapping, node source and write history. None of those counts is permission to
delete rows. The normal API refuses to purge a tombstone that still has nodes.

Source: [registry lifecycle updates](../src/Doka.EntityFrameworkCore.NestedSet/Execution/NestedSetTreeRegistryState.cs),
[tree reservation](../src/Doka.EntityFrameworkCore.NestedSet/Execution/NestedSetTreeLock.cs),
[registry metadata](../src/Doka.EntityFrameworkCore.NestedSet/Infrastructure/NestedSetTreeRegistryMetadata.cs)
and [locked purge](../src/Doka.EntityFrameworkCore.NestedSet/Features/Maintenance/NestedSetTreeRegistryPurger.cs).

## Provider lock behavior

| Provider | Registry lock behavior |
| --- | --- |
| Doka MySQL/MariaDB | Locking read/update of the exact typed registry row inside the transaction |
| PostgreSQL | Row lock on the exact typed registry row |
| SQL Server | Update/exclusive row lock on the exact typed registry row |
| SQLite | Transactional write serialization with the same public tree-identity contract |

Cross-tree operations lock both registry rows. The library asks the database to
order the typed identities and acquires locks in that order. Database comparison
semantics therefore determine ordering; CLR hashes and string formatting do
not.

## Transaction ownership

When no transaction is active, a mutation starts, commits, and disposes its own
transaction. When the context already owns a compatible transaction, the
mutation creates a savepoint, rolls back to it after a definite failure, and
leaves final commit or rollback to the caller.

```csharp
await using var transaction =
    await context.Database.BeginTransactionAsync(cancellationToken);

await groups.MoveToAsync(groupId, destinationId, cancellationToken);
context.RoleAssignments.Add(new RoleAssignment(userId, groupId, roleId));
await context.SaveChangesAsync(cancellationToken);

await transaction.CommitAsync(cancellationToken);
```

The hierarchy and domain writes must use the same context, connection, and
transaction. An ambient `System.Transactions` transaction is rejected; use an
explicit EF Core transaction.

On SQL Server, disable Multiple Active Result Sets in the connection string
(`MultipleActiveResultSets=False`). EF Core does not create savepoints when
MARS is enabled, even if no second result set is active. NestedSet checks
`SupportsSavepoints` and rejects an incompatible caller transaction before
hierarchy writes. See EF Core's
[savepoint documentation](https://learn.microsoft.com/en-us/ef/core/saving/transactions#savepoints).

On SQL Server, a caller transaction must have `SET XACT_ABORT OFF`. The library
checks this before creating its savepoint and rejects `ON` with
`InvalidTransaction` before issuing any hierarchy write. With `ON`, a
caught duplicate-key error during tree reservation can make the entire
transaction uncommittable, so rolling back only to a savepoint is impossible.
The library does not change the caller's session setting. SQL Server uses `OFF`
by default for T-SQL statements; applications that enable `ON` must disable it
before calling a nested-set mutation in the same transaction. See Microsoft's
[TRY...CATCH](https://learn.microsoft.com/en-us/sql/t-sql/language-elements/try-catch-transact-sql)
and [SET XACT_ABORT](https://learn.microsoft.com/en-us/sql/t-sql/statements/set-xact-abort-transact-sql)
documentation.

## Read consistency

The query composers do not start transactions or change isolation settings.
One scalar statement retains the provider's configured read semantics; it does
not automatically strengthen them. Collection loading through split queries
and applications executing several terminals can require several statements.

The [shared sample helper](../samples/Shared/SampleReadSnapshot.cs) demonstrates
an explicit policy for a catalog/report pair or an entire supervisor chain:

| Provider | Isolation for a sample-owned read transaction |
| --- | --- |
| Doka MySQL/MariaDB and PostgreSQL | RepeatableRead |
| SQL Server | Snapshot |
| SQLite | Serializable, deferred begin |

The owned SQLite path uses the driver's explicit deferred transaction overload.
It does not reserve the writer lock with `BEGIN IMMEDIATE` for a read-only report.
With WAL configured by the application, a concurrent writer can commit while the
report retains its original read snapshot. Rollback-journal mode has different
reader/writer blocking behavior; the helper does not change journal mode or
upgrade its reads into writes. See the driver's
[deferred transaction contract](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/transactions#deferred-transactions)
and [SQLite isolation](https://www.sqlite.org/isolation.html).

The helper disposes both its native SQLite transaction and its EF wrapper, and
balances only connection opens acquired by that attempt, including callback
failure and cancellation. An already open caller connection remains open.

The helper accepts an adequate existing caller transaction, including
Serializable, and leaves its final commit and disposal to the caller. Weaker
caller isolation is rejected before the first sample reader. SQL Server's
database owner enables snapshot isolation in advance; the helper never changes
server settings. A retry replays the complete read workflow in a new snapshot,
including catalog validation and every frontier; it cannot reuse earlier hops.
These are consumer orchestration rules, not implicit behavior of the generic
query API; the sample tests run them on every provider, see
[Test ownership](support-and-qualification.md#test-ownership).

## Retrying execution strategies

A retrying execution strategy must own the complete repeatable application
unit. Create a fresh context and transaction inside its delegate, include all
hierarchy and domain writes, and commit there:

```csharp
await using var strategyContext =
    await contextFactory.CreateDbContextAsync(cancellationToken);

var strategy = strategyContext.Database.CreateExecutionStrategy();

await strategy.ExecuteAsync(async token =>
{
    await using var context = await contextFactory.CreateDbContextAsync(token);
    await using var transaction =
        await context.Database.BeginTransactionAsync(token);
    var groups = context.NestedSet<UserGroup>().ForScope(tenantId);

    await groups.MoveToAsync(groupId, destinationId, token);
    context.RoleAssignments.Add(new RoleAssignment(userId, groupId, roleId));
    await context.SaveChangesAsync(token);
    await transaction.CommitAsync(token);
}, cancellationToken);
```

A configured retry strategy with a transaction created outside its active
delegate is rejected before hierarchy SQL. A library-owned transaction is also
rejected while retrying execution is active. These guards prevent an isolated
range update from being replayed without the application's complete unit or
idempotency decision.

This follows EF Core's documented transaction and connection-resiliency
contracts:

- [Transactions](https://learn.microsoft.com/en-us/ef/core/saving/transactions)
- [Connection resiliency](https://learn.microsoft.com/en-us/ef/core/miscellaneous/connection-resiliency)

## Savepoints and failure handling

A caller transaction keeps commit ownership. The library savepoint protects its
own mutation, including registry revision and lifecycle changes. Definite
failures roll back database work and restore structural CLR values that the
operation temporarily assigned.

Rollback and cleanup use `CancellationToken.None` after forward progress has
failed. Reusing an already canceled request token could abandon transaction
cleanup and leave context state unknown.

Owned helpers dedicated to this mandatory cleanup take no cancellation token.
The same rule applies to finalizing an already-started command: its provider
task owns cancellation, and NestedSet observes that task's terminal result
before transaction cleanup. Independently canceling the observation could race
rollback with a command that is still writing. Ordinary operations and
initialization helpers instead require explicit tokens and propagate them to
their cancellable work; a failure during initialization does not cancel disposal.

That token does not disable provider recovery timeouts. Microsoft.Data.SqlClient
6.1.6 uses its connection-string `Connect Timeout` for native whole-transaction
rollback; its default is 15 seconds. EF's ordinary command timeout does not
control that request. Set the connection's recovery budget for the application's
largest transaction and deployment; there is no universally suitable duration.
The inherited async rollback calls synchronous provider rollback after its
initial cancellation check. See the pinned
[SqlClient timeout selection](https://github.com/dotnet/SqlClient/blob/b862260e80dd3d159b812cbe5c51b933fe348afe/src/Microsoft.Data.SqlClient/netcore/src/Microsoft/Data/SqlClient/SqlInternalConnectionTds.cs#L1190-L1193),
[EF rollback implementation](https://github.com/dotnet/efcore/blob/v10.0.12/src/EFCore.Relational/Storage/RelationalTransaction.cs#L209-L254),
and [default async rollback contract](https://learn.microsoft.com/en-us/dotnet/api/system.data.common.dbtransaction.rollbackasync?view=net-10.0).

If rollback or disposal also fails, the library preserves both the operation
and recovery failures in an `AggregateException`. Discard the context and any
caller transaction. A client-side timeout is not proof that the server has
finished undoing the transaction; reconcile its final state through a fresh
connection before retrying the complete application unit.

A connection failure during commit can be ambiguous: the server may have
committed even though the client did not receive acknowledgement. The library
does not automatically replay that outcome. Discard the context, open a new
one, reconcile by stable application identity and TreeId, validate the affected
trees, and only then decide whether a new command is required.

## Tracking and coordinated saves

Explicit set-based mutations reject tracked hierarchy rows in every affected
tree because their coordinates would become stale. Hierarchy rows from other
trees and unrelated domain entities may remain tracked when they have no
incompatible pending changes.

Tracked Parent or configured-order changes use `NestedSetDbContext` or
`SaveNestedSetChangesAsync`. The coordinator:

1. snapshots original structural state;
2. determines every affected tree;
3. acquires registry locks in stable order;
4. rechecks every changed node and Parent endpoint under those locks, rejecting
   a concurrent move into an unlocked tree before saving payload;
5. invokes the application's base EF save exactly once;
6. performs structural updates inside the same locks and rollback boundary;
7. refreshes tracked coordinates and store-generated concurrency values; and
8. accepts changes only after the complete boundary succeeds.

If a changed node or Parent endpoint moved to an unlocked tree between the
initial lookup and lock acquisition, the save throws
`DbUpdateConcurrencyException` before the payload write. Retry only the
complete application unit after reading its current tree identities again.

Without this wrapper, the options-registered save guard rejects structural and
order-property changes before SQL.

### Tracker and complex-value restoration

Rollback preserves pending CLR references, collection instances and ordered list
members independently from EF's installed FK and navigation snapshots. It does
not normalize a pending graph into the graph that change detection would produce.
Collection snapshot membership is restored; the private representation of an
absent sidecar versus an empty snapshot is not part of this guarantee.
Pre-save endpoint evidence includes initially unchanged FKs. Their supplemental
recovery restores dependents whose native identity changed or whose explicitly
marked FK write ends at the captured identity, while unrelated raw
callback additions/removals remain pending. Existing changed/lifecycle captures
keep their complete pre-save graph authority. If a supplemental collection was
null but unrelated pending raw members now need a container, that new container
is retained; without those members, null is restored. This does not change the
null-storage guarantee of an existing authoritative capture.
If raw neighbor reordering conflicts with original interleaving, selected original
occurrences and unselected pending members each retain their relative order.
Clearing a round-trip FK's write flag leaves its CLR reorder pending.
That pending order does not authorize loss of the original native collection
member. Recovery checks native membership again after undoing library-owned
additions and repairs captured dependents without consuming the independent
unmarked CLR reorder. Members outside the captured dependent set remain pending.
Required-FK recovery also preserves conceptual-null intent and native dependent
buckets independently of equal scalar snapshots, including nulls already pending
before save. This does not discover unrelated unmarked payload.
If a native index was initialized from a pending raw FK, its current-value bucket
is preserved separately from the installed relationship-snapshot bucket. Both
remain independent of CLR references and inverse collection membership.

EF can promote an Unchanged OwnsOne or ordinary table-sharing peer to Modified
without setting any property flags during command preparation. Coordinated
rollback restores its captured state before replaying current/original values,
generated or temporary storage and pending CLR values. This preserves the
original save exception and allows the existing retry contract; it does not
normalize peers that were already Modified, Added or Deleted. The recovery uses
an unmodified property flag, not the whole-entity Unchanged setter that would
reject raw complex graphs. A separate complex journal restores captured CLR
containers parent-first before ordinal or scalar access. It preserves null versus
empty, list order, duplicate references and the original list, element and
optional-reference instances when a callback shrinks or replaces the graph.
Current and original native element slots remain independent: pending Deleted
originals and unregistered Detached raw additions do not become a new baseline.
Native children hidden by a previously raw-null or shortened parent retain their
independent scalar originals, flags and available old CLR instances too.
Accepted Added/Deleted owners recover their retained complex authorities before
EF cascades their lifecycle restoration. Scalar values, originals and flags
settle afterward; struct references receive their mapped CLR copyback as well.
This does not call DetectChanges or weaken the existing hierarchy guards.

A callback can compose several collection changes. Recovery preserves captured
native current/original lane lengths and holes after the temporary graph is
removed, including pending Added elements with nested lists. It does not shrink
those lanes merely to the caller's raw current CLR count. Unchanged containers
do not require indexed writes or mapped setter calls, so supported read-only
collections and copying setters keep their no-op behavior. Struct-reference
primitive collections retain their comparer-snapshotted scalar values; replaying
a captured struct box must not overwrite that restoration.

Retirement and reinstallation of native entries use separate temporary access
graphs, because a callback can shift the ordinals retirement has to walk. This
covers pending Deleted elements and their descendants, and pending Added children
of a removed owner. Field-mapped collections, the default, are staged without
touching the caller's list: no events are raised and validating `Add` code does
not run, because temporary slots can be null. A collection mapped with
`PropertyAccessMode.Property` is staged in place, since its setter could copy; its
events can observe temporary membership during rollback, and a custom type that
rejects null then receives an existing element in those slots, or none if the list
holds no element at all. Struct references
are always replayed rather than compared through caller `Equals`, and nullable
struct references restore mutable primitive collections too.

A read-only view whose hidden backing list a callback changed cannot be written
through, and a copying setter cannot keep an assigned instance. Recovery restores
their exact membership in a mapped copy or in the setter's copy, so only those two
containers can change identity. Scalars of raw CLR elements that EF never registered
are journaled and restored too. After a callback's `ChangeTracker.Clear()`, every
captured entry is tracked again with its state, values and baselines.

The operation's snapshot is the ownership boundary for complex entry handles.
Handles belonging to its captured complex preimage retain their exact native
identity, state and ordinals. Native occurrences first created after capture
are discarded from the restored caches, including nested callback additions
whose CLR parent is already gone. Those post-capture handles are invalid after
rollback; reacquire them from the restored graph rather than expecting their
old State to become Detached. Callback-created entries already included in a
managed save's later persistence-boundary snapshot remain captured authority.

Rollback may temporarily supply an access graph from captured, original and live
instances while EF restores native registrations and hidden scalar intent.
That graph is cleanup storage, not a post-callback rollback baseline. Its
failure-only receipts restore old original/live containers before final null
replay hides their paths; the captured CLR preimage is then reinstated.
Hidden struct references are read again through their retained original element
after mapped copyback, rather than through an obsolete captured struct box.
Fixed-size runtime collections are restored by slot under a supported EF
collection mapping. Struct complex references are supported; EF's rejection of
struct collection elements remains unchanged. The internal adapter validates
cached native-slot reads, mapped setters/factories and EF state/ordinal methods.
Scalar and complex-collection originals share the validated rollback-only
original-buffer writer described in D-004.
The native adapter bundle initializes when complex capture first needs its
readers. An incompatible signature in that bundle rejects capture before the
first persistence command. A distinct failure of the rollback-only original writer after definite
database rollback retains the recovery-failure/discard-context boundary.
Managed inserts also capture the exact unchanged sharing peers of callback
writes before provider preparation, without capturing unrelated tracked rows.
The [framework-boundary decision](decisions/D-004-atomic-mutations-and-locks.md)
explains native ownership and the validated framework seam. The
[test ownership](support-and-qualification.md#test-ownership) names the projects of the relevant
callback, topology, sharing-peer, and retry checks; source references do not
establish a fresh run on every permitted EF patch or engine.

### Saved inverse membership and insertion inputs

Ordinary FK updates also baseline proven saved inverse membership in prepared
collections. This applies equally to saves with or without Parent/order work and
to registered native synchronous/asynchronous saves. Raw unmarked FK values and
later command/completion mutations cannot prove an earlier write. A coordinated
save records only each native member it adds for a callback-selected owner. It
does not copy that owner's post-callback collection as a rollback baseline.
Recovery removes those additions before restoring authoritative pre-save native
snapshots, preserving other members changed through EF fixup and pending CLR
collections independently. Ordinary EF saves retain their existing transaction semantics;
an exception after their SQL committed is not a coordinated rollback.

A successful facade insertion baselines only the saved node's proven inverse
membership in an already tracked external owner. The inserted node may therefore
remain in that owner's prepared CLR collection after the node is detached, without
blocking a later save. With manual detection, that collection may contain the full
validated subtree or forest input, including future batches. This permission is
operation-local and requires exact input references, mapping and matching FK
values. Only the active batch may be saved. Unknown members, wrong relationships
and prematurely Added future inputs remain rejected. With automatic detection,
preflight still rejects prepared graphs that EF has already registered as pending
writes before the facade begins.

Generated and temporary EF values can differ from the entity's CLR member.
Candidate authorization captures both independently, so a later raw CLR key
edit cannot hide behind an unchanged EF sidecar. An unchanged, initially
captured difference is preserved; shadow properties have no CLR value to
compare. Ordinary guards also inspect CLR storage when a real sidecar could
conceal a structural change.

## Deadlocks and timeouts

Keep transactions short and use one application-wide order for domain locks and
hierarchy calls. Do not perform user interaction or remote I/O while holding a
tree lock. A deadlock victim, serialization failure, lock timeout, or SQLite
busy error fails the complete mutation and preserves the provider exception.

Investigate registry lock wait, transaction duration, cross-tree access order,
direct SQL writers, and physical query plans. Do not disable locking or split a
structural mutation into separately committed statements. See
[Deployment and recovery](runbooks/deployment-and-recovery.md).

## Direct writers

Any code that changes Scope, TreeId, Parent, Left, Right, Depth, Position, or a
configured order property can violate the contract. `ExecuteUpdate`,
`ExecuteDelete`, raw SQL, triggers, another ORM, and maintenance scripts must
not bypass the same tree locks and transaction boundary. For controlled repair,
stop writers or use the documented maintenance API and validate the exact tree
before returning it to service.

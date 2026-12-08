# Deployment and recovery

## Before deployment

Record:

- application and NestedSet package versions;
- EF Core and provider versions;
- exact database engine version and topology;
- generated migration identity and reviewed SQL;
- hierarchy tables, optional Scope columns, and typed tree-registry tables;
- expected tree count and largest-tree size;
- backup/restore point and rollback owner; and
- the application maintenance or write-drain procedure.

Apply the migration to an empty database and an upgrade fixture first. Confirm
the structural columns, derived index roles, parent delete behavior, typed
registry identity, and provider-specific collations.

Run a smoke scenario on the target configuration:

1. insert two TreeIds in one Scope and the same TreeId in another Scope, all
   with repeated bounds;
2. query a complete tree from a descendant;
3. filter ancestors by a domain property;
4. move a subtree and verify depth and position;
5. rename an automatically ordered node through `SaveChangesAsync`;
6. delete one node with child promotion;
7. roll back hierarchy plus domain data in one caller transaction; and
8. run `InTree(treeId).ValidateAsync(NestedSetValidationLevel.Full, token)`
   for every smoke tree.

Do not enable writers when the migration or validation result is uncertain.

## Incident evidence

Before attempting repair, capture:

- UTC time window and application correlation IDs;
- package, provider, engine, and schema versions;
- exact `NestedSetErrorCode` or provider error;
- transaction ownership and whether commit acknowledgement was received;
- complete Scope and TreeId identity in a protected incident record;
- lock-wait and operation metrics without adding sensitive tags;
- database deadlock/lock-timeout evidence and relevant query plans;
- tree-bound full validation reports; and
- recent migration, direct SQL, trigger, or maintenance activity.

Do not paste production identifiers, credentials, paths, user data, or role
assignments into public issues.

## Routing table

| Symptom | Case |
| --- | --- |
| Migration fails | [Migration recovery](#migration-recovery) |
| `TreeNotFound` for a tree the application expects | [Structural corruption](#structural-corruption) |
| `TreeIdUnavailable`, `TreeIdNotTombstoned`, or a growing registry | [Registry growth and controlled TreeId purge](#registry-growth-and-controlled-treeid-purge) |
| `InvalidStructure` or validation issues | [Structural corruption](#structural-corruption) |
| Deadlock, lock timeout, or `LockAcquisitionFailed` | [Lock contention and deadlocks](#lock-contention-and-deadlocks) |
| Commit exception or connection loss during commit | [Unknown commit outcome](#unknown-commit-outcome) |
| A result from another Scope | Treat as a security incident and report it through the [security policy](../../SECURITY.md) |
| Slow mutation or query | [Performance regression](#performance-regression) |

## Registry growth and controlled TreeId purge

**Detect.** Creating a tree fails with `TreeIdUnavailable`, a purge fails with
`TreeIdNotTombstoned`, or the registry table grows with the number of deleted
or merged trees. Tombstones are retained by default because they prevent a
delayed command from silently creating a new logical tree under an old
identity.

**Collect evidence.** The complete Scope and TreeId in a protected audit
record, the registry row and the hierarchy rows of that identity read through
a new context, and the application rules that govern reuse.

**Act.**

1. Authorize the administrative action separately from ordinary tree writes.
2. Prove that application retention and external-reference rules permit
   reuse, and that no delayed command, message, cache entry or backup
   workflow can still address the retired identity.
3. Call `PurgeTreeIdAsync(treeId, cancellationToken)` through a fresh
   context.
4. Record the transaction outcome and the operator identity.

The operation locks the exact tombstone and verifies that no hierarchy node
remains, including nodes hidden by application query filters. It rejects
missing identities, active rows, unsupported lifecycle values and a damaged
tombstone that still owns nodes; a failure preserves the tombstone for
investigation. Do not delete registry rows with raw SQL. If the commit
acknowledgement is lost, follow [Unknown commit outcome](#unknown-commit-outcome)
before any reuse.

**Verify.** A new context finds no registry row and no hierarchy row for the
identity before it is used again.

## Unknown commit outcome

**Detect.** A commit throws or the connection is lost while a transaction
that contained hierarchy writes was committing.

**Collect evidence.** The application idempotency or audit identity of the
command, the provider error, and the affected Scope and TreeIds.

**Act.**

1. Do not retry the same command automatically; dispose the failed context
   and connection.
2. Open a new context and locate the command through its application
   identity.
3. Read the hierarchy and related domain rows and validate every affected
   tree.
4. Complete, compensate or retry as a new explicit command.

If the application lacks a stable command identity, record that gap;
NestedSet cannot infer whether external side effects belong to the same
logical command.

**Verify.** The intended final state exists exactly once, and full
validation of every affected tree reports no issue.

## Structural corruption

**Detect.** An operation fails with `InvalidStructure`, validation reports
issues, or a tree the application expects is missing with `TreeNotFound`.

**Collect evidence.** A backup of the affected data, the full validation
report of the tree, and the recent migrations, direct SQL, triggers and
maintenance that wrote the hierarchy tables.

**Act.**

1. Stop all hierarchy writers of the affected tree, including direct SQL and
   other ORMs.
2. Run full validation and repair missing parents, cycles, duplicate keys or
   wrong business parents in the application data first; `RebuildAsync`
   cannot repair them.
3. Run `PlanRebuildAsync`, and when it reports a repairable adjacency, run
   `RebuildAsync` in a controlled transaction.

```mermaid
flowchart TD
    accTitle: Structural repair
    accDescr: Stop the writers, back up, validate, repair the adjacency until it is valid, rebuild in a controlled transaction, validate again, and roll back or restore when issues remain.
    A[Stop writers for exact tree] --> B[Back up affected data]
    B --> C[Run full tree validation]
    C --> D{Adjacency valid?}
    D -- No --> E[Repair parent/key/domain data]
    E --> C
    D -- Yes --> F[Run RebuildAsync in controlled transaction]
    F --> G[Validate again]
    G --> H{No issues?}
    H -- No --> I[Rollback or restore backup]
    H -- Yes --> J[Verify domain counts and resume writers]
```

`RebuildAsync` repairs bounds, depth and position from adjacency. Never delete
validation failures merely to let rebuild proceed. Retain before and after
counts, validation issues, repair commands, transaction result and operator
identity in the application's incident system.

**Verify.** Full validation reports no issue, and domain row counts and
representative relationships are correct.

## Lock contention and deadlocks

**Detect.** Operations fail with deadlocks, lock timeouts or
`LockAcquisitionFailed`, or `nestedset.lock.wait.duration` rises.

**Collect evidence.** The lock graph of the database while the wait is
active, transaction durations, and the order in which writers acquire
application and registry locks. On MariaDB the live lock graph is:

```sql
SELECT locked_table, locked_index, waiting_lock_mode, blocking_lock_mode,
       waiting_pid, blocking_pid
FROM sys.innodb_lock_waits;
```

Expected: one row per waiting lock. The
[MariaDB lock-wait view](https://mariadb.com/docs/server/reference/system-tables/sys-schema/sys-schema-views/innodb_lock_waits-and-xinnodb_lock_waits-sys-schema-views)
distinguishes a typed tree-registry wait from contention on the primary,
alternate or foreign-key index of the node table; in the latter case
different TreeIds do not imply independent physical index locks. Keep raw
query text and identifiers in the protected incident record.

**Act.**

1. Check whether transactions include remote calls or user interaction,
   whether application tables and registry locks are acquired in one global
   order, whether most writers target one hot TreeId, whether every writer
   uses the library, whether SQLite's single writer is exceeded, and whether
   missing indexes or stale statistics widened locked scans.
2. Fix the root cause. Do not bypass the registry lock, split one mutation
   into independently committed statements, or lower isolation to hide the
   symptom.

**Verify.** Lock waits return to their usual level and the failed operations
succeed when repeated as new units of work.

## Migration recovery

**Detect.** A migration fails before application traffic.

**Collect evidence.** The migration SQL, the provider error, the migration
history and the physical catalog.

**Act.**

1. Stop the deployment.
2. Determine which statements committed under the DDL behavior of the
   provider.
3. Restore, or apply a reviewed forward repair; do not mark migration
   history manually until the physical schema matches the migration.
4. Identify whether the ordinary EF Core path or the optional SafeMigrations
   path produced the failure; SafeMigrations has its own rejection and replay
   contract.
5. Run the migration again from a known fixture.

**Verify.** History and catalog match the reviewed model, and the smoke
scenario of [Before deployment](#before-deployment) passes.

## Performance regression

**Detect.** A mutation or query takes clearly longer than before, or lock
waits rise without more writers.

**Collect evidence.** Source and package versions, engine and provider
versions, schema, indexes, statistics, data shape, command count, affected
rows, lock waits and the actual plan.

**Act.**

1. Reproduce on controlled hardware before calling a timing change a product
   regression.
2. Compare command counts, affected rows and plans first; see
   [Performance and capacity](../performance.md).
3. Report a reproduced regression with that evidence.

**Verify.** The reproduction shows the same command counts and plans as the
reference, or the regression is reported with its evidence.

## Resume criteria

Resume hierarchy writers only when:

- migration and catalog match the reviewed model;
- the transaction outcome is reconciled;
- full validation is clean for every affected tree;
- domain row counts and representative relationships are correct;
- the writer/lock configuration is consistent; and
- the incident owner has recorded the cause, repair, and recurrence guard.

A successful rebuild without a known cause is not sufficient. Preserve a
regression test or operational control that detects the failure mode earlier.

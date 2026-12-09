# Security design

## Security objectives

1. Every query and mutation stays inside its complete Scope and TreeId
   boundary.
2. Hierarchy integrity survives failures, cancellation and concurrent library
   writers.
3. Runtime values never change the grammar of the SQL, and identifiers come
   only from validated model metadata.
4. Unsupported or ambiguous mappings, providers and transaction states are
   rejected before structural work.
5. Library telemetry gives its recipients no access to application
   identifiers or payload.
6. Library operations compose with caller-owned transactions without
   committing, disposing or duplicating them.
7. A released package is the package that the qualified commit produced.

## Assets

- Integrity of Scope, TreeId, parent, bounds, depth and position of every
  node.
- Application payload and relationships attached to the nodes.
- Separation of tenants or other partitions that the application maps to
  Scope.
- Database connection and transaction state of the caller.
- Integrity of source, dependencies, packages, symbols, SBOMs and
  attestations of a release, and the signing and publishing identities.

NestedSet is a library inside the process of an application. It opens no
listener and has no accounts, no password store and no authorization of its
own: it does not authenticate users, authorize a Scope or TreeId, define roles
or privileges, encrypt database traffic, manage credentials or protect
backups.

## Trust boundaries

```mermaid
flowchart LR
    accTitle: Trust boundaries
    accDescr: Application code passes Scope, TreeId, keys and entities to the NestedSet API. NestedSet sends parameterized expressions and transactions through EF Core and the provider to the database and reads results back. Other writers can change the hierarchy tables directly. NestedSet emits bounded telemetry to exporters. The repository passes source to the build and release workflows, which publish packages.
    Application["Application code"] --> Api["NestedSet API"]
    Api --> Ef["EF Core and provider"]
    Ef --> Database[("Database")]
    Database --> Ef
    Writers["Other writers"] --> Database
    Api --> Telemetry["Telemetry exporters"]
    Repository["Repository"] --> Automation["Build and release workflows"]
    Automation --> Packages["Packages on nuget.org"]
```

### Application to NestedSet API

Scope, TreeId, node keys, entities, ordering configuration, callbacks and the
caller's transaction cross this boundary. NestedSet validates the mapping and
the transaction state it depends on, but it does not decide whether the
caller may use a Scope, a TreeId or an operation; that authorization happens
before the call.

### NestedSet to EF Core, provider and database

Parameterized expressions, commands and transactions cross to EF Core and the
provider, and rows and catalog metadata come back. EF Core, the provider and
the database own transport, command execution, isolation, collation and
locking. Rows can be malformed or changed externally, so validation and
rebuild never infer safety from plausible bounds alone.

### Other writers to the hierarchy tables

Raw SQL, triggers, scripts, migrations and other ORMs can write the hierarchy
columns without the registry lock and outside a library transaction. They are
privileged application code; NestedSet cannot prevent them from corrupting a
tree.

### NestedSet to telemetry exporters

Activities and metrics cross to the exporters the application selects, which
can have wider access and longer retention than the database.

### Repository to build and release workflows

Repository content, dependencies and downloaded artifacts cross into the
build and release workflows. Code of a pull request is not trusted to
publish.

## Threats and controls

### Cross-Scope or cross-tree access

**Threat.** A key or bound from one tenant or tree causes reads or writes in
another.

**Controls.** A scoped facade binds one non-null Scope. Anchor queries resolve
TreeId and bounds in the same database expression, and every result predicate
uses both; explicit tree queries bind TreeId directly; see
[Scope and TreeId isolation is structural](#scope-and-treeid-isolation-is-structural).

**Residual risk.** Selecting a Scope or TreeId is not an authorization; the
application authorizes the selection.

### Structural corruption through concurrency

**Threat.** Two writers interleave gap shifts or moves and produce overlapping
or missing coordinates.

**Controls.** One transaction or savepoint covers each mutation, and the
typed registry row of the tree serializes its writers; cross-tree operations
lock registry rows in database order; see
[Structural mutations are atomic and serialized](#structural-mutations-are-atomic-and-serialized).
Validation and rebuild detect and repair damage from the explicit adjacency.

**Residual risk.** A writer that bypasses the library can corrupt the
structure; the operator coordinates every writer.

### Injection and identifier confusion

**Threat.** Scope, key, ordering or payload values or mapped identifiers
change the meaning of SQL.

**Controls.** Values remain EF parameters, identifiers come from finalized
relational metadata and provider quoting, and mapping selectors are direct
property expressions; see [SQL inputs remain data](#sql-inputs-remain-data).

**Residual risk.** Raw SQL of the application and provider defects stay
outside the library.

### Unauthorized hierarchy changes

**Threat.** A caller uses a valid facade for a Scope, TreeId or operation it
may not access.

**Controls.** Scope and TreeId are explicit arguments and never presented as
authorization; the samples keep roles and privileges in application code; see
[Secure deployment requirements](#secure-deployment-requirements) and the
[exclusions of the security policy](../../SECURITY.md#exclusions-and-ownership).

**Residual risk.** The application authenticates and authorizes before it
calls the facade.

### Transaction confusion and duplicate effects

**Threat.** Partial statements commit, a retry duplicates a logical command,
or a failed save leaves tracked state inconsistent.

**Controls.** The mutation executor owns begin, commit and rollback or a
savepoint; a retrying execution strategy is accepted only while its delegate
owns the complete caller transaction; cleanup does not take the canceled
token; see [Failure behavior preserves evidence](#failure-behavior-preserves-evidence).

**Residual risk.** A connection failure during commit leaves the outcome
unknown; the application reconciles it.

### Denial of service

**Threat.** Very large trees, deep imports, lock contention or broad queries
consume CPU, memory, rows or transaction time.

**Controls.** Queries stay composable, mutations use set-based SQL, traversal
is iterative, structural indexes are generated, independent TreeIds lock
independently on server databases, and bulk, validation and rebuild use
bounded batches and document their memory; see
[Performance and capacity](../performance.md).

**Residual risk.** The library has no universal node limit; the application
limits request sizes, authorizes maintenance and sets timeouts.

### Sensitive diagnostic disclosure

**Threat.** Metrics or traces expose tenant keys, user or group names, folder
paths, SQL, connection details or exception payload.

**Controls.** Library signals carry only constant operation, outcome,
provider and error classifications; see
[Diagnostics do not export application data](#diagnostics-do-not-export-application-data).
Validation reports return node keys only to the direct caller.

**Residual risk.** Telemetry of the application, EF Core and the provider has
its own privacy contract.

### Silent TreeId reuse

**Threat.** A deleted TreeId becomes available again and a new tree inherits
references meant for the deleted one.

**Controls.** Complete-tree deletion leaves a tombstone, and only the
separate purge operation removes it; see
[TreeId reuse is an explicit administrative action](#treeid-reuse-is-an-explicit-administrative-action).

**Residual risk.** The application authorizes the purge and keeps the audit
evidence it needs before an identity is reused.

### Supply-chain substitution

**Threat.** A package, tag or release asset is replaced between
qualification and publication.

**Controls.** The release binds the qualified commit, the package bytes, the
signed tag, provenance, SBOMs, the repository signature of nuget.org and the
immutable release; see
[Release evidence belongs to the released bytes](#release-evidence-belongs-to-the-released-bytes)
and the [release process](../release-process.md).

**Residual risk.** A single maintainer releases; every step is verifiable
afterwards, but no second person reviews it.

## Abuse cases

- A caller supplies the node key of another tenant
  ([Cross-Scope or cross-tree access](#cross-scope-or-cross-tree-access)).
- Two requests move subtrees of the same tree at the same time
  ([Structural corruption through concurrency](#structural-corruption-through-concurrency)).
- A script changes bounds with direct SQL during operation
  ([Structural corruption through concurrency](#structural-corruption-through-concurrency)).
- A sort value or payload contains SQL syntax
  ([Injection and identifier confusion](#injection-and-identifier-confusion)).
- An authenticated user calls the facade for a Scope they may not access
  ([Unauthorized hierarchy changes](#unauthorized-hierarchy-changes)).
- A retrying execution strategy replays an isolated range update after an
  unknown commit
  ([Transaction confusion and duplicate effects](#transaction-confusion-and-duplicate-effects)).
- An unauthenticated request starts a rebuild of a ten-million-node tree
  ([Denial of service](#denial-of-service)).
- Telemetry configuration adds tenant identifiers as metric tags
  ([Sensitive diagnostic disclosure](#sensitive-diagnostic-disclosure)).
- A deleted tree identity is reused by an ordinary insert
  ([Silent TreeId reuse](#silent-treeid-reuse)).
- A moved tag or a replaced draft asset is published under a qualified
  version
  ([Supply-chain substitution](#supply-chain-substitution)).

## Assurance cases

A linked test file shows where the evidence is; only a run that names its
commit, its dependency versions and its server shows that the claim held.

### Scope and TreeId isolation is structural

**Claim.** A documented query or mutation stays inside its complete Scope and
TreeId; keys or bounds of another Scope or tree never resolve an anchor,
parent, ancestor, descendant, subtree or tree.

**Argument.** TreeId is required model metadata, and Scope must be bound when
it is configured. Anchor, range, parent, sibling, validation, repair and lock
expressions of the
[store](../../src/Doka.EntityFrameworkCore.NestedSet/Storage/NestedSetStore.Queries.cs)
include the complete identity. Bounds deliberately repeat across trees and
Scopes, so correctness never relies on globally unique coordinates.

**Evidence.** The
[hierarchy tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Hierarchy)
and the
[scope alias tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/ModelCompatibility/ScopeAliases)
repeat keys, TreeIds and bounds across partitions, use wrong-Scope keys and
cross-Scope parents, and compare provider-native identity equality on every
database.

**Assumptions.** The application authorizes the Scope and TreeId a caller
selects.

### Structural mutations are atomic and serialized

**Claim.** A completed mutation leaves parent, bounds, depth and position
consistent, and library writers of the same tree serialize through its
registry lock inside one transaction or savepoint.

**Argument.** The
[mutation executor](../../src/Doka.EntityFrameworkCore.NestedSet/Execution/NestedSetMutationExecutor.cs)
puts every range, adjacency, registry, payload and refresh step into one
transaction or caller savepoint. The
[tree locks](../../src/Doka.EntityFrameworkCore.NestedSet/Execution/NestedSetTreeLocks.cs)
lock the typed registry row of `(Scope?, TreeId)` before structural reads and
writes and order multi-tree requests by database identity.

**Evidence.** The
[transaction tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Transactions)
inject failures after intermediate updates and check rollback and savepoints;
the
[concurrent writer tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Concurrency/ConcurrentWriterTests.cs)
coordinate writers with barriers instead of sleeps and validate the final
trees.

**Assumptions.** Every writer of the hierarchy columns uses the library.

### SQL inputs remain data

**Claim.** Runtime Scope, key, ordering and payload values stay parameters,
and physical identifiers come from the finalized EF model.

**Argument.** Values enter EF expressions as parameters. Identifiers come from
finalized relational metadata and the quoting of the provider; the fluent
mapping accepts direct property expressions, not identifier strings.

**Evidence.** The
[parameter tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Queries/EnterpriseTests.Parameters.cs)
inspect the parameterization of generated commands, and the
[contract tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Contracts)
compare binary, string, numeric and generated keys across providers.

**Assumptions.** The application does not build raw SQL against the hierarchy
tables from untrusted input.

### Failure behavior preserves evidence

**Claim.** Unsupported providers, mappings, transaction states and retry
boundaries fail before structural work, and cleanup preserves the original
failure.

**Argument.** Registration validates the provider identity and the mapping
before a context writes.
[`NestedSetException`](../../src/Doka.EntityFrameworkCore.NestedSet/Errors/NestedSetException.cs)
carries a stable code; cancellation stays cancellation; cleanup runs without
the canceled token and keeps both the operation failure and a restoration
failure. An unknown commit outcome is reported as unknown.

**Evidence.** The
[error contract tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Diagnostics/ErrorContractTests.cs)
and the
[commit outcome tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Transactions/CommitOutcomeTests.cs)
cover missing nodes, cycles, invalid mappings, contexts, transactions and
imports, cancellation before and during work, rollback failure and an
ambiguous commit.

**Assumptions.** The application reconciles an unknown commit outcome from a
new context.

### Diagnostics do not export application data

**Claim.** Library metrics and activities carry only bounded classifications
and no keys, Scope or TreeId values, entity or table names, SQL, messages or
payload.

**Argument.** The
[telemetry](../../src/Doka.EntityFrameworkCore.NestedSet/Diagnostics/NestedSetTelemetry.cs)
builds tags only from constant operation, outcome, provider and error
vocabularies; measurements are durations, lock waits, affected rows, batch
counts and rebuild node counts. It reads no operation result and no exception
message.

**Evidence.** The
[diagnostics tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Diagnostics/DiagnosticsTests.cs)
subscribe to the activities and meters on success, failure, cancellation and
lock paths and reject identifiers, names, SQL, messages and payload.

**Assumptions.** Telemetry of the application, EF Core and the provider is
configured under its own privacy policy.

### TreeId reuse is an explicit administrative action

**Claim.** A deleted TreeId stays reserved until an explicit administrative
purge.

**Argument.** Complete-tree deletion leaves a typed tombstone in the same
transaction. The
[purger](../../src/Doka.EntityFrameworkCore.NestedSet/Features/Maintenance/NestedSetTreeRegistryPurger.cs)
locks that tombstone, verifies that no filtered or hidden node remains and
deletes exactly one registry row; missing, active and damaged identities are
rejected.

**Evidence.** The
[purge tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Mutations/Facade/NestedSetMutationFacadeTests.Purge.cs)
cover deletion without reuse, a successful purge, deliberate reuse, active
and missing identities and a damaged tombstone that still owns nodes.

**Assumptions.** The application authorizes the purge and keeps the evidence
it needs before reuse.

### Release evidence belongs to the released bytes

**Claim.** Release identity, the authorized signature, provenance, the
qualified package content and the readback from nuget.org agree before a
release is accepted.

**Argument.** The
[release workflow](../../.github/workflows/release-candidate.yml) qualifies a
commit of a release line, builds the candidate once, attests it and publishes
exactly those bytes after the signed tag and the approval; a credential
exists only in the publish job.

**Evidence.** The attestations of a release and the steps of
[Verify a release](release-verification.md).

**Assumptions.** The settings in
[Repository settings](../operations/repository-settings.md) are in place.

## Secure deployment requirements

- Authorize the Scope, TreeId and operation before calling NestedSet: the
  library treats them as data, not as permissions.
- Route every write of the hierarchy columns through the library: a direct
  writer bypasses the registry lock and the transaction.
- Grant the runtime and migration accounts only the DML and DDL they need:
  NestedSet adds no privilege and requires none beyond its tables.
- Select the transport security of the connection: NestedSet passes the
  options of the provider through unchanged.
- Restrict and limit maintenance operations such as validation, rebuild,
  bulk import and purge: their cost grows with the tree.
- Back up and test the restore before hierarchy migrations or a bulk repair:
  a repair rewrites many rows.
- Keep credentials and protected data out of telemetry tags and incident
  evidence: exporters can have wider access than the database.

## Review triggers

A control does not replace another: a valid checksum does not replace the
identity of the signer, and an attestation does not replace the package
signature or the behavior at run time. A review confirms that each claim
still matches `SECURITY.md`, follows every new trust boundary through its
argument, names the tests behind every new control, and changes or removes a
claim whose evidence no longer exists. It is due on any of these events:

- A new provider, database family, package or target framework.
- A new SQL construction or identifier path.
- A change of transaction, lock, Scope, retry or `SaveChanges` behavior.
- A new telemetry signal or tag.
- A public bulk or maintenance API that changes resource ownership.
- A change of publication, signing, attestation, workflow permissions or
  secret access.
- A confirmed vulnerability, a bypass, a privacy incident or an upstream
  advisory that affects a boundary above.

# Performance and capacity

Nested sets exchange write amplification for fast ordered hierarchy reads. The
package keeps client work iterative and bounded, while database range updates
remain proportional to the affected coordinate suffix in the worst case.

## Allocation measurement and Unicode counting

Numerical allocation, retained-heap, and timing observations are optional
BenchmarkDotNet measurements. They do not determine the success of ordinary
tests, builds, CI, or release qualification. This includes former absolute,
per-entry, incremental, and warm-baseline byte allowances. A larger warmup,
changed limit, or favorable retry does not establish the cause of a sporadic
measurement difference.

Functional and structural checks remain blocking: exact results, hierarchy
invariants, rollback state, command/parameter cardinality, configured admission
limits, resource ownership, and actual live/released reference controls.
Physical index-byte limits remain provider/schema contracts. Benchmark workload
and configuration checks verify meaningful execution without accepting or
rejecting a numerical measurement. `MemoryDiagnoser` reports allocation and GC
observations; it does not reproduce the retired retained/peak-heap estimator.

The `Category=CollectorSensitive` unit tests observe garbage-collector
lifetimes, including the unloading of collectible modules, and therefore run
without coverage instrumentation; every other test runs with coverage. The
two selections are complementary, so each test runs exactly once. Their
assertions verify ownership and reachability, not numerical allocation
ceilings.

### Unicode counting contract

The common Unicode counter reuses one immutable framework `SearchValues<char>`
for the complete surrogate range. Its bounded initialization runs once; warmed
counting allocates no buffers or boxes in Debug or Release. Exhaustive code-unit
and malformed-surrogate controls retain its scalar-counting contract.

## Cost model

Let `n` be the node count of one TreeId and `s` the size of a selected subtree.

| Operation | Dominant work |
| --- | --- |
| Tree read | Tree-local `(Scope?, TreeId, Left)` range; examined rows and downstream work depend on the plan and application filters |
| Children | Indexed `(Scope?, TreeId, ParentId, Position)` range |
| Ancestors | A valid tree returns at most `Depth` strict ancestors; containment visits and temporary work depend on the actual plan |
| Insert | Opens a two-coordinate gap and may update a tree suffix |
| Move | Stages `s` rows and shifts source and destination ranges |
| Delete with promotion | Deletes one node, reparents direct children, closes one gap |
| Delete subtree/tree | Deletes `s` rows and closes or retires the selected tree |
| Full validation/rebuild | Linear structural projection and iterative traversal |
| Bulk import | Linear compact plan plus bounded database batches |

TPT, table splitting, and entity splitting require a mapping-aware deletion
path because EF cannot translate their deletes as one `ExecuteDelete` statement.
It reads at most 128 primary keys per batch and caps each batch at 900 key
parameters, then deletes dependent table fragments before principal fragments.
Client memory is bounded by the batch; database round trips scale with the
number of batches and mapped tables. A hierarchy mapped to one table, including
inline `OwnsOne` values, retains the one-statement delete path when it is the
principal of that table.

Depth alone does not determine read cost, and a shallow wide tree can still
have expensive early inserts. Inspect the actual data shape and provider plan.

SQLite repair and bulk-finalization writes expose each bounded key batch to
the unique NodeKey or `(Scope, NodeKey)` index. A correlated unique-key lookup
checks exact TreeId membership inside the same UPDATE. Without collected statistics,
combining TreeId and key predicates directly had selected a complete-tree
range scan for every batch in the million-row qualification. The current
shape requires neither `ANALYZE` nor an implementation-named index hint.
Regression plans cover scoped composite keys, converted unscoped keys, and
an adversarial physical table name that could shadow the membership alias.
See [SQLite query planning](https://sqlite.org/optoverview.html) and
[EXPLAIN QUERY PLAN](https://sqlite.org/eqp.html).

PostgreSQL's generated tree paths use `TreeId IS NOT NULL`; the conventional
nullable self-FK path uses `Parent IS NOT NULL` and has a root companion.
The required TreeId keeps every row in the structural indexes. Tree equality
queries can use them, while FK principal checks cannot substitute a scope-only
structural scan for their Scope/NodeKey lookup. During a large uncommitted
import, automatic analysis can observe no committed rows and invalidate the
cached RI plan, even though the importing transaction sees its growing rows.
The measured failure scanned over 400,000 rows per new child. Filtering only
the Parent index left a second structural scan eligible. The final model
excludes these generated paths from that principal check without an FK,
planner-setting, or maintenance bypass.

The nullable-parent regression records ordinary principal, dependent, and root
plans without requiring one cost-based index choice. Separate eligibility
controls use `SET LOCAL enable_seqscan = off` inside an owned transaction.
They verify the root index's actual column order, predicate, validity,
readiness, and nonunique definition, the available access paths, and unchanged
row counts and root keys. Missing-index and wrong-predicate controls must fail
that proof, and a session control verifies restoration after rollback. Those
controlled plans establish eligibility; they are not ordinary-query performance
evidence or runtime planner settings.

Separate native `PREPARE` tests use `SET LOCAL plan_cache_mode = force_generic_plan`
and verify the server's generic/custom counters. Their labeled eligibility
controls also disable sequential scans locally: Parent equality admits the
dependent partial index, root selection admits its companion, and principal-only
lookup excludes both. Error and actual execution-cancellation controls restore
both planner settings and remove only the test-owned prepared statement.
A preexisting statement-name rejection must preserve the caller's statement
and session state. Owned rollback and deallocation remain protected after
caller cancellation. These plan controls do not replace the actual million-node
import or change runtime planner settings.
Review the [migration and index ownership contract](guides/migrations.md#postgresql-index-predicates)
and PostgreSQL's [partial-index rules](https://www.postgresql.org/docs/17/indexes-partial.html)
and [plan invalidation](https://www.postgresql.org/docs/17/sql-prepare.html).

## Scope and TreeId design

Scope is an optional application partition such as tenant or volume. TreeId is
the concurrency and coordinate partition inside that Scope. Two trees with
the same node count may both use bounds `1..2 * nodeCount` while locking
independent registry rows on server databases.

Choose one TreeId for nodes that must support atomic cross-branch moves. Split
independent write-heavy hierarchies into different TreeIds. A permanently hot,
very large tree remains a serialized nested-set write partition; an adjacency,
path, or database-native hierarchy model can be a better choice for that
workload.

## Query discipline

- Start from `InTree(treeId).Nodes`, `TreeContaining(nodeKey)`,
  `SubtreeOf(nodeKey)`, `ChildrenOf(nodeKey)`, or `AncestorsOf(nodeKey)`.
- Add translatable payload predicates before materialization.
- Keep the built-in no-tracking behavior for read-only work.
- Project only required columns for large results.
- Order a complete hierarchy by Left; a payload-only sort flattens levels.
- Add application indexes for frequent payload filters that the structural
  indexes cannot cover.
- Inspect actual provider plans after schema or distribution changes.

For qualified unconverted integral and `Guid` node keys, changed-key resolution
and save refresh use the provider's collection-parameter transport. Parent-change
dependency planning uses bounded ordinal endpoint batches so source and target
anchors remain exactly correlated under database equality. The lock and affected
refresh plans contain one request per distinct Scope/TreeId pair in the provider
representation; registry locking still resolves database-equal aliases under
provider semantics. Save refresh combines affected Scope and TreeId intervals in
bounded queries. A NodeKey that is an EF key by itself is correlated by key
alone. A scope-qualified NodeKey is correlated with its projected Scope when
that Scope also has native integral or `Guid` equality, so identical NodeKeys
in different scopes remain distinct without one refresh query per scope. Other
Scope types resolve aliases in SQL first, then issue one native key query per
matching tracked scope. Converted keys and custom equality mappings use bounded
ordinal rowsets whose branches match Scope and NodeKey together; the native path
is never assumed from the CLR type alone. Tracked-row capture for Parent changes
applies the locked-tree filter once outside each rowset, so one statement holds
a key batch plus at most 64 locked trees instead of their product.

The explicit mutation guard uses the same qualified collection transport for
unchanged tracked candidates with native NodeKeys. It groups captured keys by
Scope and applies that Scope's native SQL predicate with the key collection.
This preserves duplicate NodeKeys in separate scopes without a Scope/NodeKey
cross product. Each group's unique key array is built once before requested
tree batching; Doka's equality join receives a deduplicated collection.
At most 64 complete requested trees appear in each probe; a
large native key collection remains one collection parameter rather than one
scalar parameter per key. The scalar fallback packs at most 768 candidates
before grouping by provider Scope. One predicate contains those qualified
groups, so many small Scopes do not cause one query each. Candidate predicates
are built once and reused across requested-tree batches. Definite affected
provider representations still
fail before any database command; unresolved collation aliases and externally
moved rows are checked after all requested locks are held. After the awaited
membership probes complete, the executor rechecks the mutation context and
captured tracker identities before structural writes.

`EF.Parameter(...)` explicitly selects collection parameter translation where
the provider supports it. EF Core 10's default parameterized `Contains`
behavior is not itself evidence of a single collection parameter. Doka's
qualified path uses a `JSON_TABLE` equality join for indexed lookup; other
accepted providers use their verified collection membership translation.
Capability checks include mapped conversion and supported store transport,
not only the key's CLR type. Tests inspect generated commands, parameter
count, late affected membership, and the scalar-pack/request-batch boundaries.
See [EF Core 10 collection translation](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/whatsnew#improved-translation-for-parameterized-collection)
and [collection parameter modes](https://learn.microsoft.com/en-us/dotnet/api/microsoft.entityframeworkcore.parametertranslationmode?view=efcore-10.0).

Other bounded key collections explicitly use `EF.MultipleParameters` where
the finalized property has a qualified native CLR type without a converter.
The same metadata-aware policy applies to every multi-value consumer,
including sorted bulk refresh. This per-query selection remains
stable when the application chooses a global Constant or Parameter collection
mode. Converted scalar keys retain balanced, mapped equality predicates even
when their model CLR type is an ordinary integer or string. This conservative
qualification policy does not assert that EF cannot translate converted IN.
Single-value and explicitly scalar rowset filters do not create collections.
The scalar guard
allows at most 1,536 padded candidate and Scope parameters plus 128 parameters
for 64 complete requested identities, for a bound of 1,664. This stays below
EF's SQL Server threshold; regressions inspect the actual parameterized commands
rather than relying on the unpadded collection length.

Scalar probes select the constant `1` with a one-row limit and use `0` to
represent no match. The complete indexed predicates and 768-candidate pack
remain intact. EF's `Any` shape introduced an outer `EXISTS` expression whose
height was counted across SQLite's nested resolution scopes; a large converted
pack exceeded the default depth limit. The direct first-row shape avoids that
extra scope while materializing at most one scalar value. Native collection
probes retain their qualified membership path. Deployment-specific lower
SQLite limits require separate qualification; see
[SQLite expression-depth limits](https://www.sqlite.org/limits.html#max_expr_depth)
and the pinned translation and resolver sources in
[D-012](decisions/D-012-typed-tree-runtime.md#sources).

For `n` uncertain tracked entries, `r` requested trees, and `g` captured Scope
groups, the native membership path issues at most
`g * ceiling(r / 64)` guard queries; an unscoped hierarchy has one group.
This is the source algorithm's bound for
the membership probes, excluding registry locking and operation queries; it
is not a measured latency claim.
Initial definite-identity capture uses a lazy hash set of complete
`(Scope, TreeId)` pairs with provider-representation comparers resolved once.
Its expected client work is `O(n + r)`; identity size, converter cost, and hash
collisions can still affect that work. This does not certify CPU throughput.
The scalar fallback issues at most
`ceiling(n / 768) * ceiling(r / 64)` membership queries, including when a pack
contains many small Scopes. Scope-qualified predicates preserve exact key
ownership. Improving transport does not remove the tracked snapshot cost.

Automatic reorder resolves the changed identities of each scope in batches of
at most 64 keys, so a save that changes thousands of ordered nodes stays below
provider parameter limits, including for converted keys. Under
`AllowManualPlacement`, changed nodes are placed one at a time in criterion
order. When one tree's changed nodes span several batches, that order is read
again from the database: with one key filter up to 64 keys, otherwise by
streaming the tree's keys in criterion order.

Each sibling-permutation write batch also exposes its minimum and maximum
`Right` as a native range predicate. The exact disjoint intervals remain in
the filter, so intervening subtrees are unchanged. The envelope allows a
bounded index seek when an optimizer otherwise treats the interval disjunction
as a residual predicate. The SQLite regression checks actual generated writes
both before and after `ANALYZE`; it does not depend on a CPU-time threshold.
See [SQLite range and OR planning](https://www.sqlite.org/optoverview.html).

Wide multi-tree lock plans use one JSON rowset parameter for global database
ordering on every provider. This avoids scalar-parameter ceilings without
sorting independent chunks in the client. The ordering query is one statement;
actual registry lock acquisition still executes one or two statements per
TreeId. A forest with many independent trees therefore has command count
proportional to its TreeId count even though ordering uses one parameter.
Forest payload writes share 64-node batches across trees; they do not issue an
EF save for each root. The 131-root regression requires exactly three saves.

After acquiring those locks, a coordinated save rechecks each changed node's
current TreeId before its payload write. This bounded projection prevents an
order change from writing in a tree reached by a concurrent move but absent
from the lock plan. Parent moves in the save use the existing transaction and
registry locks; only their current endpoints are resolved after earlier moves
in the same save. No nested mutation savepoint or second lock acquisition is
required for each Parent change.

## Mutation discipline

- Keep hierarchy and related domain writes in one short application
  transaction.
- Use `InsertSubtreeAsync` or `InsertForestAsync` when the complete topology is
  already available.
- Keep network calls and user interaction outside the transaction.
- Do not track a complete tree before issuing a set-based mutation.
- Scale concurrent writers across independent TreeIds.
- Treat sustained lock wait on one TreeId as a data-model signal.

## Memory behavior

Ordinary reads remain deferred and do not materialize results inside the
library. Single-node mutations retain metadata and small structural values;
range shifts execute in the database.

Structural Parent values carry an inline presence bit and typed NodeKey, so
nullable value-type parents do not require one boxed value per structural
row. NodeKey, TreeId, and Scope remain typed through facade scalar dispatch,
feature state, registry requests, and active single/bulk staging. Generic
dispatch and nullable join/setter delegates are closed during cached
initialization, rather than rebuilding those specializations for each
operation or node. A Scope binding allocates its private typed carrier once;
operations read it by casting the carrier reference. EF metadata assignment,
sparse original rollback values, heterogeneous refresh projections, and
registry ordering remain explicit boundaries where a non-generic framework
contract may require boxing. Refresh projections include application-defined
concurrency properties alongside structural roles; their bounded mixed result
rows do not become an alternate retained identity model.
Managed-save groups create typed entity wrappers once from the heterogeneous
pending entries. Explicit-mutation identity guards use the public typed
property-values getter; one live `CurrentValues` wrapper serves multiple reads for an entry and is
retained by each guard candidate for late verification. It reflects current
changes rather than replacing the independently owned identity snapshots.
A cached per-key Parent adapter reads the mapped nullable representation
without per-row reflection or boxing through an object-valued property getter.
CLR value access can avoid fresh boxing, while the values wrapper still
allocates, including constructor complex-property lists in EF 10.0.12, and
shadow storage may already contain boxed values. A single-role read retains
the public typed property-entry getter to avoid that values-wrapper cost for
one value. This is not a zero-allocation claim for every EF mapping or proof
of lower total guard allocation. Candidate state stays inline rather
than retaining one additional candidate object per tracked entry.
The private buffer uses 64-record blocks so growth copies only its small
directory, not all earlier records and property-entry references. It uses no
pool or global cache that could retain application entries after the guard.
An `InTree` query and its tree facade share one owned TreeId snapshot. This
synchronous handoff does not require another clone. Store and lock requests
keep independent snapshots because their operation lifetimes and ownership
differ. The context-scoped store reuses its immutable Scope/TreeId query;
no cached query escapes that context's lifetime.
The warmed public-value regression reuses one wrapper for integer and converted
Parent reads plus Left, Right, Depth, and Position across 100,000 iterations.
It allows at most 4,096 allocated bytes for that fixed CLR-backed fixture,
including an observable accumulated result. The budget detects per-read
boxing or wrapper recreation; it does not qualify every shadow or property-bag
representation as allocation-free.
`TypedProviderComparerTests` isolates warm native identity comparison: 20,000
iterations for integer, Guid, and present nullable-parent representations
allow at most 16,384 allocated bytes. This fixed budget detects per-pair
boxing without measuring CPU speed or database latency.
Configured converted values keep their necessary converter boundary. The
converted comparer regression compares typed equality with direct Matches
using the same converter work, allowing at most 16,384 additional bytes across
20,000 warmed iterations. It checks provider aliases and hashes as well as
allocation, so skipping the converter cannot satisfy the contract.

An explicit mutation with uncertain tracked hierarchy entries retains their
independent key, Scope, and TreeId snapshots until native membership and late
tracker checks finish. Its client memory is proportional to that tracked set;
collection transport reduces database commands, not the required snapshot
ownership. Native transport adds one deduplicated key array per captured Scope
group, constructed once and reused across request batches. This storage is
linear in captured keys rather than multiplied by the requested tree count.
The guard does not retain entry wrappers for unrelated entity types or another
full entity graph. Converted key fallback keeps each query expression bounded
even when the captured tracked set is large.

The [scale regression](../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Concurrency/NativeTrackedIdentityGuardTests.Scale.cs)
retains functional membership, transport, and rejection assertions. Numerical
guard, unrelated-tracker, and forest-import observations belong to optional
BenchmarkDotNet workloads rather than fixed byte acceptance ceilings.

Bulk planning and full rebuild use iterative compact buffers and bounded
64-entity write batches. The documented engineering target is at most 512 MiB additional managed heap
for one million operated nodes above the existing caller inputs. This is a
fixture-specific investigation target, not a current qualification gate or a
universal application-memory guarantee.
Provider and framework allocations during the operation remain included;
pre-existing application payload and an already populated change tracker are
outside that additional-heap budget.
Full tree validation and rebuild plans retain at most 1,024 individual issue
keys while counting every violation by code. Public reports use this bounded
issue-key representation.

When a coordinated `SaveNestedSetChangesAsync` has hierarchy candidates, it
snapshots every tracked EF entry before its payload save. An unrelated save
without hierarchy candidates takes the ordinary EF path. Snapshot cost grows
with tracked entries and mapped values, including unrelated entity types. The
payload save and `SavingChanges` callbacks can alter those entries. A later
hierarchy failure must restore their original tracker state. Filtering the
snapshot to affected trees would violate that rollback contract. Keep
long-lived contexts and unrelated tracked graphs out of latency-sensitive
hierarchy saves. See
[EF Core SaveChanges](https://learn.microsoft.com/en-us/ef/core/saving/),
[save events](https://learn.microsoft.com/en-us/ef/core/logging-events-diagnostics/events),
and [tracked entry state](https://learn.microsoft.com/en-us/ef/core/change-tracking/entity-entries).
The 20,000-entry, 15-scalar-property snapshot workload keeps its exact mutable
value and failed-save restoration controls. Its former 60-million-byte warm
allowance is historical; numerical capture costs are optional BenchmarkDotNet
observations, not functional test thresholds.

Library-owned insertions validate their plan once at EF's relational persistence
step. That check reads only EF's pending write set and snapshots only ordinary
callback writes; queries and saves outside a managed insertion add no
interception work beyond one weak-table lookup per save.

The [manual-detection benchmark families](../benchmarks/README.md#feature-families)
compare identical explicitly marked work on MariaDB/MySQL. Raw foreign payload
is left unchanged in both measured workloads; its unsaved behavior and callback
write/rollback contracts are tested separately. Full native comparisons must
run sequentially after other host workloads have finished. Their results do
not introduce a CI/RC timing gate.

### Prepared imports and recovery costs

Prepared-owner imports retain complete validated input membership while only the
active 64-node wave may enter EF persistence. Guard work is distinct from input
planning, tracking, EF fixup, database commands and full rollback snapshots.
Streaming owner checks avoid rebuilding a full reference set per wave; saved
member searches are grouped by owner/navigation. Immutable getter metadata can
be cached, but live FK values and configured comparers are evaluated again.
Arbitrary mutable callbacks can still require O (N * W) live inspection for N
members and W waves. Bounded tracking alone does not establish linear total
import time or a 100,000-node extrapolation.

Recovery retains the preimages required by the
[manual-detection contract](configuration.md#manual-change-detection) and
[bulk restoration boundary](guides/bulk-import.md#failure-and-restoration). An initially
unchanged FK may still need endpoint evidence. A selected entry can retain a
wide owner's memberships, and complete coordinated snapshots remain linear in
the tracked graph. A small inverse-addition receipt is bookkeeping, not the
complete capture/recovery cost. An earlier implementation that loses required
state is a correctness-cost control, not an equivalent-result speed baseline.

Ordinary FK, shared-table peer and complex graph scenarios retain separate
functional controls and optional BenchmarkDotNet measurement boundaries. Complex journals are allocated only for complex
state. Complete capture, same-lane restoration and detected native rebinding
are measured independently at their declared widths, including 20,000-row
capture/restore controls and 128/2,048-row detected-rebind controls. The large
same-lane case does not qualify every detected path. Failure-only access graphs,
receipt replay and orphan cleanup belong to exceptional recovery rather than
successful-save allocation.

Shared model/process metadata is warmed in a separate disposed one-node context
before cold-map controls create their measured context. The measured native map
remains cold. Do not hide map initialization inside warmup or charge unrelated
process startup to a fresh-map budget. Existing complete-capture and restoration
ceilings remain authoritative; lower sampled stack weights are not exact byte
savings. Historical complex-capture comparisons without a verifiable raw-input
manifest do not establish a current performance claim.

The [tracker recovery contract](transactions-and-locking.md#tracker-and-complex-value-restoration)
defines native membership, complex topology, sharing peers, and retry. No
hardware-dependent timing becomes a CI or release gate.

### Saved relationship completion

Relationship completion consumes an insertion wave once and retains only inputs
with potential external collection relationships. Its early return creates no
batch array, candidate list or collector. Arrays and lists use their existing
storage through a read-only span; other producers retain their ordinary
enumeration cost. Complete native-entry and CLR-reference sets come from the
successful save guard instead of being rebuilt here. The retained references
add a bounded per-scope cost rather than a per-node buffer, and do not extend
the managed-save bypass lifetime. The ordering and persistence authority are
specified in the [save and recovery contract](transactions-and-locking.md#tracking-and-coordinated-saves).

Table resolution retains its required-property snapshot while avoiding an outer
copy. Source/target identity selection scans the existing result list and keeps
missing-before-ambiguous error precedence. The relevant source and controls are
listed in the [manual-detection contract](configuration.md#manual-change-detection).

## Qualification targets

### Capacity targets

| Area | Target |
| --- | --- |
| Correct tree size | 10 million nodes readable and fully validatable |
| Width | 1 million direct children without recursive client traversal |
| Depth | 100,000 levels without call-stack recursion |
| Bulk import | 1 million nodes in one atomic batched operation |
| Bulk/rebuild memory | Engineering target for the documented fixture: 512 MiB additional managed heap for 1 million nodes; diagnostic, not a CI/RC ceiling |
| Anchor query | One SQL command without loading the anchor entity first |
| Single-table structural mutation | Command count independent of node count, width, and depth |
| Independent writers | At least 64 writers on different trees without a global library lock |
| Hot tree | 64 writers serialize without deadlock or structural damage |
| Cross-tree move | Stable database lock order for opposing moves |

These are release qualification targets, not latency guarantees for arbitrary
hardware. Repository tests enforce deterministic width, depth, planning,
command-count, affected-row, and concurrency properties.
Mapped payload deletion across TPT or split tables instead uses bounded key
batches; its command count grows with the number of deleted rows. The
single-table structural target does not promise constant command count for
every mapping or for bulk import and rebuild.

### Real relational capacity cases

The shared [capacity suite](../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Capacity/CapacityTests.cs)
executes through the existing provider projects. Its fixture contains actual
persisted rows, rather than an in-memory plan extrapolated to a larger size:

- Ten million nodes are streamed through the public tree query and checked by
  Full validation. An independent oracle checks every structural field through
  scalar aggregates over primary-key ranges of at most 100,000 rows. It also
  counts missing expected keys and unexpected keys outside the fixture range.
- One root and one million direct children pass through public atomic forest
  import. The original caller inputs have non-sentinel structural values,
  which also exercises retained rollback snapshots.
- A chain reaches Depth 100,000, with 100,001 stored nodes. Full inspection
  and public rebuild exercise iterative traversal on the real database.
- One million corrupted rows pass through public rebuild in 15,625 bounded
  repair statements. Failure and cancellation at the last batch must undo
  earlier repairs and preserve the registry revision.
- Failure and cancellation at the final import refresh occur after every
  million-node payload wave. All inputs and the tree reservation must restore.

Read-only fixture seeding uses bounded server-side `INSERT SELECT` batches
after registering the root through the public API. It does not qualify bulk
import throughput. Import and rebuild cases use their production paths and
aggregate-only observers; the observer never retains a list of SQL commands
or parameters. Small 129-node cases verify wide/deep seeding and the same late
failure boundaries before a full-size run.

The oracle does not materialize entities or increase command timeouts. Its
root/child branches explicitly check nullable Parent values, avoiding nullable
inequality compensation inside a table-wide predicate. The range limit bounds
each statement rather than reducing the total fixture checked. Oracle
regressions cover wide and
deep fixtures, every structural field, missing/replacement keys, and damage on
both sides of the 100,000-row boundary.

Ordering-refresh arrangements also use native `INSERT SELECT` batches, with
at most 10,000 children inserted per statement and only the root tracked by EF.
Root registration and every child batch share one transaction. Mapped parameters
preserve provider representations, including binary Guid and converted enum
values. This bounds client setup memory and insert cardinality without reducing
the measured forest or changing command timeouts. It is a fixture control,
not a production throughput measurement. The seeding regressions
verify stored values, command counts and early/late failure rollback.

Run the capacity and scale cases of one database line with the `scale` lane
of the provider script; they carry the trait `Lane=Scale`:

```bash
./eng/testing/test-provider.sh mariadb123 artifacts/providers/mariadb123 scale
```

Run full-size capacity cases of several databases one after another on a
shared local Docker host; each fixture releases its own database. In Rider,
the personal **Skip tests from categories = Capacity** preference keeps
ordinary Run All selections free of these datasets; run the **Capacity**
category node on its own when they are needed. Ignored cases in a Rider
session are not executed evidence, and the preference does not filter CLI or
CI runs.

Shared functional fixtures, including the persisted-capacity suite (`CapacityTests`
and its Oracle tests), impose no per-command SQL or native undo latency
target. Their contexts set EF command timeout to zero and remove the applicable
native command/transaction limits. MySQL/MariaDB use zero connection command
timeout, PostgreSQL zero command timeout, SQLite zero default timeout, and
SQL Server zero connection timeout for its native transaction waits. This
keeps machine speed and transient load out of the correctness assertions.

Caller cancellation and deliberately injected failure boundaries remain active;
the outer test runner owns end-to-end stopping of a hung run. Dataset sizes,
resource budgets and exact exception, data and registry-revision assertions are
unchanged. Explicit timeout-contract tests retain their deliberate overrides.
These settings belong to functional test fixtures and are not a production
configuration recommendation. Unexpected aggregate errors retain their inner
exceptions in test output.

MySqlConnector creates native transaction commands outside EF's command-timeout
setting; SqlClient uses its connection timeout for native rollback. The earlier
SQL Server diagnosis observed server undo continuing for about 33 seconds after
the injected failure. See the [MySQL transaction source](https://github.com/mysql-net/MySqlConnector/blob/2.6.1/src/MySqlConnector/MySqlTransaction.cs),
[Npgsql command timeout](https://www.npgsql.org/doc/connection-string-parameters.html#timeouts-and-keepalive),
and [SQLite defaults](https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/connection-strings#default-timeout).
SQL Server under x64
translation on the local Arm host remains outside Microsoft's supported-host
release qualification. See [provider recovery timeouts](transactions-and-locking.md#savepoints-and-failure-handling)
and [supported-host requirements](support-and-qualification.md#platform-matrix).

The [server 64-writer suite](../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Concurrency/ConcurrentCapacityTests.cs)
holds 64 distinct existing registry locks simultaneously on server engines,
then commits and fully validates all trees. The [common writer suite](../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Concurrency/ConcurrentWriterTests.cs) releases 64
writers against one existing root and verifies dense persisted positions on
all engines. A canceled server contender retains both callers' earlier
application writes. SQLite cannot hold independent write transactions
simultaneously because its database-wide writer boundary precedes tree locks.

## Deterministic CI and RC contracts

Shared integration contracts live in the non-runnable specification library
and execute through concrete suites in the owning provider projects.
Provider-exclusive checks retain their actual engine and fixture ownership.
Functional capacity/scale cells remain required; numerical observations do not
select a blocking lane. Collector-sensitive lifetime cases retain narrow
uninstrumented isolation; [Support and qualification](support-and-qualification.md#test-ownership)
lists the test projects.

CI and RC do not gate on numerical timing, throughput, allocation, retained heap,
working set, or CPU observations. They verify:

- final structure, scalar results, and payload state;
- SQL command, hierarchy-update, affected-row, and parameter cardinality;
- independent geometry, membership, provenance, and rollback oracles;
- query shapes and eligible index paths with explicit provider boundaries;
- iterative wide/deep work and configured admission/transport limits; and
- ownership, release, and deliberately retained lifetime controls.

The existing benchmark contract project checks workload validity, native case
selection, fixture restoration, and error handling without launching statistical
measurements. BenchmarkDotNet execution, including `Dry`, is explicitly selected
outside these mandatory test runs. Numeric measurements remain informational.

## Development benchmarks

The [BenchmarkDotNet guide](../benchmarks/README.md)
owns launcher options, fixture lifetimes, diagnostics and output formats.
Measurements run explicitly in isolated .NET 10 Release processes; they impose
no CI/RC throughput threshold or automatic merge decision.

```sh
dotnet run --project benchmarks/Doka.EntityFrameworkCore.NestedSet.Benchmarks \
  -c Release -- --list flat

dotnet run --project benchmarks/Doka.EntityFrameworkCore.NestedSet.Benchmarks \
  -c Release -- --engine MariaDb --nodes 1000,10000 --shape Wide,Balanced \
  --trees 4 --tracked 0,1000 --filter '*MoveBenchmarks*' \
  --artifacts artifacts/benchmarks/move-mariadb

dotnet run --project benchmarks/Doka.EntityFrameworkCore.NestedSet.Benchmarks \
  -c Release -- --diagnostics --engine SqliteMemory --nodes 10000 \
  --shape Balanced --trees 4 --filter '*InsertBenchmarks*' \
  --artifacts artifacts/benchmarks/insert-sqlite-diagnostics
```

Every execution needs an explicit benchmark selector. Listing and help acquire
no database. Core-only cases likewise have no database owner. Native profiles
use the existing digest-pinned Testcontainers with fixed resources, no
application credentials and pooling disabled. Run comparisons sequentially;
other tests or benchmarks can contend for the same host.

Reset-dependent families restore the database/tracker outside timing and await
one operation per observation. Their default job has three warmup and twelve
target iterations. Read-only reports and expression construction use throughput
calibration. A dry run checks execution/export, not comparative performance.
Consumer validation, query construction, materialization and result creation
inside the selected operation remain measured work.

Retain raw results and credential-free provenance: start/end source identity,
SDK/runtime, package versions, engine/image, resource limits, dataset and actual
job settings. Changed source, hardware, packages or data starts a new comparison
series. Preserve adverse observations and outliers. Warmup does not establish
stationarity; inspect each launch's chronology and operation count.
Allocated bytes and GC counts do not measure retained heap, peak memory or
server memory. Process-wide asynchronous observations can include background
provider allocations. Untimed command diagnostics observe SQL/effect boundaries
separately; their UPDATE counts exclude result-producing reader writes and do
not represent physical I/O or complete write amplification.

Construction, full reads, materialization and the isolated EF ownership
experiment are separate measurements. The [benchmark regression project](../tests/Doka.EntityFrameworkCore.NestedSet.Benchmarks.Tests/Doka.EntityFrameworkCore.NestedSet.Benchmarks.Tests.csproj)
experiment. The [benchmark regression project](../tests/Doka.EntityFrameworkCore.NestedSet.Benchmarks.Tests/Doka.EntityFrameworkCore.NestedSet.Benchmarks.Tests.csproj)
runs in Debug and Release; Debug rejects actual measurements before resources.
Functional lifecycle tests validate workload structure independently of the
test build's JIT optimization status. A separate control verifies that the real
configuration retains BenchmarkDotNet's critical optimization validator: Debug
assemblies fail measurement eligibility and Release assemblies pass it. No
production validator is disabled to make functional tests pass in Rider.

## Query composition and actual consumer profiles

The [composition contract](guides/query-composition.md) adds expression-building
operators, not another database engine. Construction must not read a node,
enumerate a payload, compile an application predicate, or retain a context in a
global cache. Execution cost still depends on the relational result and plan.
With options registration, source-sensitive ancestor composition and downstream
filters over its owned markers can defer expression work to EF compilation.
Cold compilation and cache-hit execution therefore need separate complete-reader
observations. A reduction in public builder time/bytes does not by itself prove
that end-to-end work or allocation decreased. Compilation-local root sharing
owns no result, context or application query cache.

| Query shape | Work that must remain visible in its qualification |
| --- | --- |
| Multiple subtree anchors | Every requested anchor's range and every matching occurrence |
| Ancestor projection | Actual structural depth, including hidden intermediate levels |
| Any owner | Visible matching-owner existence, without asserting a complete path |
| Nearest owner | Candidate selection before value rejection; no farther fallback |
| Complete path | Visible stored direct edges over the selected upper-to-lower interval |
| Mixed-direction walk | Every intermediate occurrence and each leg's independent conditions |
| SignalLab report | Actual metadata predicates, three fact sources, catalog and grouped scalar results |
| Supervisor selection | Actual role, membership and routing predicates, per-origin reduction |
| Supervisor chain | Finite snapshot-bound frontier batches, cycle and overflow statuses |

Combining overlapping anchors intentionally repeats occurrences. If there are
`a` anchors with `r` matching rows each, an unreduced projection can contain
`a * r` rows. A complete path of depth `d` can require `d` edge checks for each
relevant occurrence. Nested sets do not make unrestricted overlap or every
business predicate constant-cost. Select anchors and payloads explicitly, keep
domain predicates in SQL, and aggregate before materializing reports.

The shared path proof uses indexed identity/direct-parent checks for distances
zero, one and two, then retains the general visible-edge proof for longer
paths. Nearest handles a visible self candidate before its strict-ancestor
lookup. These are equivalent execution shapes with adversarial regression
coverage; they are not depth limits or permission to skip a hidden edge.
For one edge, its already visible endpoints supply the typed Parent comparison
directly. For two edges, one visible middle alias supplies both links, both
containments and both edge predicates. Nullable converted keys and the
principal collation still define equality; a forest still checks both TreeIds.
Scalar CASE expressions keep the path proof out of observed premature
semijoin evaluation. The database still chooses its actual execution plan.

Endpoint validation removes a repeated visibility lookup only when an alias
comes from the exact bound query expression. A different facade, raw set,
optional outer-join endpoint, mixed set branch or changed query-filter policy
retains its membership check. This is a conservative source proof, not a
substitute for Scope/TreeId isolation or an assumption that equal CLR types
have the same mapping.

The source-wide visibility proof is reused only within one compositor call;
each selected alias still needs its own provenance proof. Internal path aliases
already bound to that source retain TreeId equality in a forest, while a
tree-bound query needs only their coordinate relation. External aliases retain
the complete mapped identity and source-membership check. Direct parameter
replacement avoids allocating synthetic lambdas and argument arrays per edge.

The [query-cache controls](../tests/Doka.EntityFrameworkCore.NestedSet.Unit.Tests/Unit/Queries/Composition/CompositionQueryCacheTests.cs)
observe actual asynchronous EF compilation. Changing captures, Scope, TreeId
and fixed-cardinality anchors must reuse a warm shape while a changed projection
requires another compilation. Query-cache reuse does not prove small commands,
cheap parameter processing or efficient native plans.

The sample applies `EF.Parameter` to finite catalog arrays and routing indices.
This per-expression override keeps their collection transport independent of
criterion count without changing the application's global EF options. The
cardinality-change control switches from one to sixteen criteria, then changes
their tenant and values: it checks both result freshness and actual compilation,
command and binding stability. EF still extracts parameters and computes the
cache key on each ordinary execution; reusing a query or expression object does
not remove that work. See the [EF 10 collection change](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-10.0/breaking-changes#parameterized-collections-now-use-multiple-parameters-by-default)
and [EF's execution pipeline](https://github.com/dotnet/efcore/blob/v10.0.13/src/EFCore/Query/Internal/QueryCompiler.cs).

Query-only scalar reads use the exact mapped CLR property or field when EF's
metadata resolves that member to the same property. This reduces method-marker
arguments and reflection during warm parameter extraction. Shadow, indexer and
complex roles retain their EF property markers; neither branch invokes an
application getter. Renamed columns and differently named backing fields are
qualified by actual scalar queries, including deliberately throwing getters.
No query/context cache, compiled application predicate or EF internal service
replacement is introduced.

Containment retains both coordinate comparisons and states their implied
overlap limits explicitly. Under the stored `Left < Right` invariant, this
preserves the same results while exposing finite ranges to either existing
coordinate index. Equality on Scope/TreeId followed by a bounded coordinate
range fits the documented
[PostgreSQL multicolumn B-tree rules](https://www.postgresql.org/docs/17/indexes-multicolumn.html).
Actual plans still qualify whether the optimizer uses that access path.

Doka's legacy strict ancestor route uses an independent relation of distinct
NodeKey, TreeId, Left and Right coordinates for visible nonleaf owners. Mapped
owners rejoin by identity after containment. The relation carries no application
payload and cannot deduplicate caller occurrences, but adds a population pass
and temporary structural storage. It remains available when a selection needs
hierarchy decorrelation or either required public provider capability is absent.

Eligible independent selections with the verified source binder instead share
selected structural coordinates across their source envelope and exact pairs.
Source-derived Scope/Tree points expose the existing Right index without a
generated ancestor property. The ordinary strict route also requires the existing
verified ordered-join capability. Only positively identified MySQL receives a
second binding over matched identity pairs without deduplicating occurrences.
MariaDB and unknown engine identification keep source-only binding. Both routes
use ordinary source hydration and directed owner hydration. MySQL's recursive
matched-pair completion fence separates repeated direction changes from one
merged payload/EXISTS optimizer search. Each binding
completes its own source; distinct logical operations are not one global source
evaluation. This boundary can limit downstream predicate pushdown and adds
intermediate work. Necessary envelope limits never replace exact containment,
visibility, or final mapped endpoints. The additional envelopes add
construction cost.

Unranked UserGroups requests retain the inclusive relation only when an explicit
start group and the membership primary key prove at most one origin. Other
requests use strict ancestors plus exact authorized self memberships. Necessary
membership keys select the strict sources, then the original authorized origins
rejoin before group windows, roles, routing, and path decisions. No count query,
guessed cardinality, or weakened hierarchy-source guard selects the path.

An additional MySQL LATERAL experiment did not meet the selective-work target:
one selected row still caused 100,001 owner index tuples to be visited. It was
not adopted. A public configured-engine API is sufficient to select a supported
dialect, but is not proof of an efficient ancestor access path. A separate
source-sharing/index contract requires native proof before replacing the
corresponding strategy. The bounded ordinary route and optional generated-index
route have separate qualification; neither is inferred from the engine name.

### Optional ancestor index and shared-source boundaries

[`HasAncestorIndex()`](configuration.md#optional-ancestor-index) adds a generated
nonleaf flag and an ascending `(Scope?, flag, TreeId, Right, Left, NodeKey)`
index. Existing bounds/ordering indexes remain. It is opt-in because coordinate
writes maintain another index and the index occupies database storage.
The [capability table](configuration.md#current-query-capabilities) defines
read eligibility; [current capability contract](configuration.md#current-query-capabilities)
defines source sharing, narrow coordinates and late mapped hydration.
A schema option or provider feature alone proves no workload benefit.

Compare the exact source selection and downstream predicates, complete reads,
construction/read allocations, coordinate writes and allocated index pages on
both native engines. Attribute application-table work separately from hierarchy
work and keep application indexes identical. `Any`, `Contains` and negated
existence need their own plans: local directed edges can change semijoin eligibility.
The indexed inclusive strategy directs structural matching and final owner
hydration separately while leaving source hydration ordinary. Both native
engines must retain the complete bag and unchanged work budget; identical SQL
or correct result counts alone cannot establish a stable efficient plan.
Do not merge source occurrences or discard collection identifiers to make a
plan faster.

#### Endpoint provenance construction

Endpoint inspection uses operation-local lexical scopes and memoized stable
paths; it never caches a context, caller capture or completed query globally.
Named mappings, independent paths and mutable query carriers cannot borrow a
visibility proof. Opaque object-typed query carriers do not gain provenance by
casts, `as` or `AsQueryable`, and no application getter runs to recover it.

The [endpoint proof controls](../tests/Doka.EntityFrameworkCore.NestedSet.Unit.Tests/Unit/Queries/Composition/CompositionSourceBindingEndpointTests.Scaling.cs)
retain fixed 64/128/256 KiB limits at shared-source depths 12/24/48 and a 256 KiB
ceiling for alternating depth-24 paths. All require zero construction I/O

### Construction observations and transport contracts

Query construction allocations are diagnostic BenchmarkDotNet observations.
They cover the actual SignalLab and UserGroups builders and their request,
criterion, metadata, snapshot, grid, and ranking variants. A simpler generic
query is not a substitute for a selected consumer workload. Former absolute
and incremental byte allowances and their handwritten sampling loops are not
current CI or RC acceptance criteria.

The independent functional boundaries remain blocking:

| Boundary | Required behavior |
| --- | --- |
| Scalar hierarchy/report projection | No hierarchy entity materialization or tracker growth |
| Scalar or aggregate composed query terminal | One async reader command with its caller token |
| SignalLab validated report | One catalog read and one grouped report read in the same snapshot |
| SignalLab request, snapshot, and grid | Exact selected grain, identity, duplicate rejection, and complete results |
| Supervisor selection | Server-side ranking/uniqueness and bounded status/evidence transport |
| Chain frontier | Configured batch, visit, result, continuation, and cycle admission limits |

These contracts use real sample assemblies. They preserve rejection, ambiguity,
rank, and reader-failure cases independently of numerical measurements.
Additional includes and EF's `AsSplitQuery()` policy can produce multiple
statements; the single-reader boundary applies to the qualified scalar and
aggregate shapes, not arbitrary entity loading.

The chain reader applies its overflow probe in SQL after semantic selection
and before async enumeration. EF can internally buffer when a retry strategy
is active; a client-side row counter alone would act too late. Returned-row
limits bound transport and buffering, not server-side scans or sorting. See
[EF's internal-buffering documentation](https://learn.microsoft.com/en-us/ef/core/performance/efficient-querying#internal-buffering-by-ef).

The pure person reducer keeps one canonical occurrence per distinct person,
sorts those people, and retrieves the selected person's original evidence.
For `R` occurrences and `P` people this takes `O(R + P log P)` work and `O(P)`
rank storage, plus the returned evidence. Highest priority and Nth-person rank
remain different rules; ranking must not replace the continuation rule.
Server reduction similarly separates canonical ranks from the evidence join.
These source-level bounds do not establish a database optimizer's complexity.

Unique and highest-priority selection use linear winner/cursor passes without
building a distinct-person rank map. Nth-person selection retains its rank
storage. Unique, priority and Nth-person selection still snapshot caller-owned
winning evidence slots; `All` retains its existing direct evidence forwarding. Only
the internal reader's explicitly owned fresh buffer may be retained directly
when every occurrence belongs to the winner. Chain continuation retains the
hop and shared prefix node without allocating a one-element occurrence array
for each logical path. Convergent paths do not preallocate routing storage from
the unrelated full frontier count.

Type-group ordinals select full mapped paths before membership, routing or
edge validation. Eligible-group ordinals first qualify and deduplicate groups,
then select an ordinal and rehydrate its exact visible endpoints by key.
Every returned person still passes the same membership, role and routing
conditions. The endpoint/date-only path proof is reused for that selected
group rather than embedding a second complete hierarchy expansion. Native
PostgreSQL controls count emitted and join-rejected tuples separately, each
multiplied by actual loops; they reject a small final result backed by a
quadratic intermediate.

Both single-group windows admit at most one found group per origin. When the
person witness proves a unique person, that group's membership key also proves
one occurrence, so its group, distance and priority are already complete
evidence. Those windows do not rejoin the complete candidate relation again.
Other windows still restore every original occurrence, including repeated
support in different groups and worse-priority occurrences of the winner.

The sample's period condition reads at most one constant-one witness. Every
matching period contributes the same value and an empty relation contributes
zero, so overlapping periods preserve existence without multiplying edges or
selecting a business period. This keeps the period proof scalar: flattening
its EXISTS had joined repeated parent periods to all children before matching
the exact child key. Null-day and inclusive date rules remain unchanged.

`All` transports one source marker, one marker per visible origin, and each
original candidate occurrence directly in the same reader. It does not join
the complete evidence back to every origin. A nonempty origin therefore costs
one additional marker compared with a null-extended combined row. These are
real SQL rows: chain reads count them against the unchanged `MaxResultRows`
and batch/probe limits before buffering. Empty origins retain their explicit
NotFound status; markers never become evidence or deduplicate people.

Native MySQL/MariaDB rank and origin profiles therefore measure the original
command's seven session `Handler_read_*` request deltas on one open connection,
before executing EXPLAIN. An empty-status control and a fully drained primary-key
lookup calibrate the observation. Work budgets grow with actual people,
occurrences, origins and criteria rather than their pairwise cross-products.
The counters include logical requests, including some optimizer-time work;
they are not physical I/O, rows examined, or peak temporary memory. Index
condition pushdown can examine several index entries within one request. Raw
executed plans and materialized output remain separate observations. See
[MySQL status scope](https://dev.mysql.com/doc/refman/8.4/en/show-status.html),
[handler counters](https://dev.mysql.com/doc/refman/8.4/en/server-status-variables.html#statvar_Handler_read_key)
and [index condition pushdown](https://dev.mysql.com/doc/refman/8.4/en/index-condition-pushdown-optimization.html).

### Shared medium, wide and deep populations

The [composition capacity suite](../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Querying/Composition/Performance/HierarchyCompositionCapacityTests.cs)
uses 10,000 and 100,000 persisted nodes, wide and balanced shapes, anchor counts
1/10/100/1,000, and selective/broad facts. The existing capacity suite supplies
the larger one-million and ten-million populations and the 100,000-level chain.
Composition assertions run on those existing populations; the samples do not
seed a second million-node matrix.

The existing [capacity tests](../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Capacity/CapacityTests.cs)
own each population and its lifetime. Each listed test has a combined outcome:
structural work, generic composition profiles and actual consumer profiles
must all complete before that test passes.

| Owning test | Persisted population | Measurement and assertion order |
| --- | --- | --- |
| `AsAsyncEnumerable_TenMillionPersistedNodes_AreReadableAndFullyValid` | Ten million wide nodes | Stream and validate; run generic and actual consumer reads; assert all results. |
| `InsertForestAsync_MillionDirectChildren_StayWithinAdditionalHeapBudget` | One root plus one million children | Measure public import; run both read-profile families; retain the original import heap, save-count and parameter assertions. |
| `RebuildAsync_MillionNodeTree_StaysWithinAdditionalHeapBudget` | One million nodes, temporarily balanced | Run both read-profile families before repair measurement; restore wide adjacency and corrupt bounds; measure rebuild and assert the original repair contract. |
| `RebuildAsync_DepthOneHundredThousand_ValidatesAndRebuilds` | 100,001 nodes at depth 100,000 | Validate and measure rebuild; run generic deep and actual consumer profiles; assert all results. |

Record the owning test, population, read profile and measured phase with a
failure. A composition or consumer failure can prevent later structural
assertions from running; an earlier completed import/rebuild measurement does
not turn that combined test into a pass. Conversely, a read-profile timeout
alone does not establish an import or rebuild regression. Independent xUnit
outcomes would require an explicit shared-population lifetime. Preserve the
existing hooks and populations when diagnosing the current combined cases.

Deep profiles vary 1,000/10,000/100,000 levels and 1/10/100 selected facts.
Dense self-candidate acceptance/rejection, strict dense acceptance/rejection,
a root owner, and controlled nested anchor overlap are separate cases. The
strict forms exclude self and use 100 facts at each depth: acceptance requires
the actual direct parent, and rejection requires the root instead and must
not fall back to it. SQL, parameters and native plans accompany
the observations. Statement count, exact result bags, DTO/entity counts,
and tracker state remain assertions. Construction allocation and elapsed times
are diagnostic BenchmarkDotNet observations, not release thresholds.

The [consumer capacity adapter](../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Querying/Composition/Consumers/CompositionConsumerCapacityProfiles.cs)
uses the actual signal and UserGroups query builders over read-only structural
views of that same population, with bounded application payload. Its reversible
identity conversion and tree binding have dedicated unit tests. This proves
the consumer query's use of a large structure; it does not qualify migration or
write behavior for `ToView`, nor the storage cost of a large physical period
table. The ordinary sample migration and provider tests cover the actual
physical sample schema separately.

The chain observer retains an executed plan for every reader in each 2/4/8-hop
original-path and expanded-membership profile. Diagnostic replay occurs after
the measured operation. Each reader's file repeats the whole-chain header;
its elapsed time and logical result count must not be summed as per-reader
measurements. SQLite EQP describes access shape, not actual operator row counts.

### Optional paired measurements

`CompositionConstructionBenchmarks` and `CompositionExecutionBenchmarks`
compare generic expressions with an application-LINQ reference of the same
semantics. `SignalReportConstructionBenchmarks`, `SignalReportingBenchmarks`,
`UserGroupSelectionBenchmarks` and `UserGroupChainBenchmarks` call the actual
sample code. Construction and prepared relational execution are distinct
measurements. Every reference must return the same statuses, multiplicity,
dates and branch decisions before its timing is meaningful.

`SignalReportingBenchmarks.Api` measures the actual `ReadAsync`, including request
snapshot and validation, its shared read snapshot, one catalog reader, ordinal
catalog validation, one aggregate reader and scalar grid creation. `Reference`
snapshots the request inside each measured invocation and retains the same
catalog, transaction and result semantics around its explicit-LINQ aggregate.
The current API consumes both readers incrementally; the reference still calls
`ToArrayAsync` before the shared synchronous validation adapters. Their SQL and
result contracts remain comparable, but the end-to-end timings include different
consumption and buffering costs. They do not isolate the query-composition cost.
Preparation and final equivalence checks are outside both measurements;
optional observers are absent from timed consumer contexts.

The chain reference compares bounded application orchestration while sharing
the structural candidate primitive. It is not an independent reimplementation
of the entire SQL translation stack. Report that boundary with the result;
do not attribute every difference to NestedSet's six compositors.

`UserGroupSelectionBenchmarks.Api` measures construction, asynchronous execution
and application result reconstruction together. Its `Prepared` case builds and
asynchronously warms the actual selected query outside measurement, then times
EF execution and scalar materialization. Reconstruction and full reference
comparison run afterwards. `Reference` reads all eligible evidence and applies
the same person-selection rule in the application; it is not an independent
SQL implementation. Prepared execution therefore has a narrower boundary than
either complete consumer and is reported separately.

These BenchmarkDotNet profiles use the existing launcher, provenance and
diagnostics. They add no workflow gate or portable CPU baseline. Run the
functional benchmark tests first, then select a small paired profile on a
stable source tree before expanding the matrix.

### Provider plan boundaries

Provider-specific expressions must preserve the same structural contracts.
Self-first owner decisions, selected-anchor key boundaries and separate self
or non-leaf expansion are physical strategies to qualify against the actual
profile. Query-bearing predicates and direction changes need their own plans:
an early boundary can prevent a later selective predicate from reaching a
broad intermediate relation.

An internal UNION can retain EF row identifiers for owned and ordinary
collection projections, but deduplication can also materialize a large
structural relation before an outer payload filter. That is a strategy
trade-off, not permission to deduplicate a caller's occurrence bag. Qualify
MySQL and MariaDB independently even when they share a provider; a broad-case
improvement can accompany a severe selective-case regression.

MariaDB 10.11 merges a joined application source into the composed query
and can then read a tree's index prefix once for every source row. In the
dense prior-candidate profile this read 2,000,000 rows against a budget of
998,600; the same source bound once with the provider's
`WithMaterializedSource` read at most 300,000 rows on every MySQL and MariaDB
line. On MariaDB 10.11, bind a joined source that feeds a composition operator
before composing, as the
[dense path work tests](../tests/Doka.EntityFrameworkCore.NestedSet.MySql.Tests/Querying/Composition/Performance/DensePathWorkTestBase.cs)
do, and qualify the bound query on every line it runs on.

Configured-engine detection permits a MySQL-specific related-first correlation
without guessing from model annotations or private options. Its current public
provider prerequisite is listed in
[configuration](configuration.md#current-query-capabilities). Both UNION branches join
independent selected-key sets back to mapped entities so EF retains identifiers
for both endpoints' collections. The boundary contains selected keys, not all
structural pairs. Dated qualification distinguishes the portable-provider
results from that feature-enabled strategy. The current published Doka 10.7.0
declaration does not transfer an earlier private build's performance to the
shipping package; fresh public-binary qualification remains separate.

The subtree-pair work test,
[`ObservePairProfilesAsync_ConfiguredProviderPairs_PreserveSemanticsAndQualifyAvailableNativeWork`](../tests/Doka.EntityFrameworkCore.NestedSet.MySql.Tests/Querying/Composition/Performance/HierarchyCompositionWorkTests.cs),
executes the same result, command, materialization and native-work observations
for the actual provider installation. Its fixture does not configure
`HasAncestorIndex`, and the test does not require source binding. The public
configured-engine capability determines its assertions: available MySQL support
must satisfy the optimized strategy and unchanged proportional-work budgets;
an unavailable capability must retain the portable strategy and full semantics
with explicit unqualified work observations. The selected strategy cannot choose
the weaker assertion branch, and neither installation creates a skipped test.
This older subtree fast path and the optional indexed-ancestor path have
independent prerequisites. Neither an index option nor the public
`WithMaterializedSource` API alone supplies configured-engine detection.

The SignalLab consumer selects unique owners of filtered facts before projecting
their ancestors and joining the original facts back. Expanding a broad anchor
first materialized ten million structural pairs before its sparse measurement
join. The upward formulation preserves overlapping anchors and every physical
source, metric and day without that unnecessary expansion.

Within that upward formulation, distinct measured Node/Day pairs share their
day-specific path and metadata proof before facts rejoin. A scalar distinct
Anchor/Node/Day boundary prevents merging that proof into each metric/source
contribution. The final join restores every original physical fact and applies
its own measurement-type rule before aggregation. Equal-valued facts are never
deduplicated, overlapping anchors remain independent, and Nearest still selects
its owner before rejecting its value. The additional query-construction work
is reported separately from complete EF allocation and native database work.

The SignalLab builder reuses immutable, request-free fact projections and fixed
owner/member/operator expressions. Its privately owned measurement and period
query roots are bound to each construction; requests, contexts, completed
queries and parameter values are never stored in a global cache. The library's
provenance guard remains intact. Metadata filters run before the temporal
filter because both are pure AND conditions on the same Anchor/Node/Day row.
Nearest still selects its owner from the unchanged tree before testing its
values, so this physical ordering cannot introduce fallback to a farther owner.
Both DISTINCT proof boundaries and restoration of the original fact bag remain.

The catalog reader filters requested `(type, field)` and `(type, field, value)`
bindings together, rather than reading every field and choice of each selected
type or using independent lists that admit crossed pairs. Its alternatives
have logarithmic expression depth without a new criterion-count limit. SQL
collation can still overmatch an alias, so ordinal post-read checks remain
mandatory. Snapshot helpers preserve first-use order and owned buffers while
deduplicating criteria. Incremental catalog validation retains scalar evidence;
aggregate consumption stores selected sums and foreign duplicate identities,
without retaining DTO histories. Both readers complete and dispose before their
post-read rejection checks. Duplicate rejection precedes final checked grid
sizing, and the final reference array retains requested order and
missing-versus-zero cells. Neither path reserves the full sparse output grain
as a lookup capacity.

The sample uses bounded membership scans for axes of up to eight selections and
lazy maps above that boundary, without per-axis recent-ordinal state. Nonempty
completion uses counted offsets; empty selected-total grids create only missing
cells after duplicate rejection and checked sizing. Repeated selections retain
first-occurrence identity. Small repeated axes use bounded stack spans; larger
repeated axes use proportional arrays. A terminal dictionary resize is capped
only for a new identity when actual stored groups fill the dictionary and exceed
half the representable grain. Capacity comes directly from the dictionary;
sparse inputs do not trigger eager Cartesian reservation.
Actual `ReadAsync`, isolated materialization and expression construction are
separate observations. Allocation savings do not imply lower CPU or reader latency;
record smaller asynchronous and adverse native cases as well as large grids.
The fixed unit budgets remain distinct from native consumer work allowances.

For invariant long Doka paths, invalid children are grouped into coordinate
blocks independently of each outer occurrence. A child is invalid when it lacks
its visible, allowed, consecutive direct parent. In a valid nested set, such a
child blocks the upper-to-lower path exactly when its Left is in
`(upper.Left, lower.Left]` and its Right reaches `lower.Right`. A nullable MAX
over those Right values proves existence without a reserved key or coordinate.
The upper endpoint's own incoming edge is excluded; the lower endpoint is included.

The block width is `1 + floor(sqrt(maximum visible Right))`, computed in the
same SQL statement. Integer modulo defines exact block starts without an
overflow-prone end-coordinate addition. Complete interior blocks need only their
maximum Right; the two endpoint blocks retain the exact Left predicate. Summary
joins use mapped Scope/Tree identity, and fringe joins additionally use the
endpoint's block. Unscoped models omit Scope entirely. Original caller rows and
payload multiplicity are never grouped or deduplicated by this internal proof.

Three independent grouped sources avoid correlated rematerialization. Successful
long paths can therefore build the visible failure relation three times, a real
preprocessing and temporary-storage tradeoff. With dense valid coordinates, the
subsequent proof inspects block summaries and at most two blocks of points per
occurrence, rather than all `B` failures for every occurrence. Its partition work
is proportional to `R * (M / W + W)`, where `M` is the maximum visible coordinate
and `W` the derived width, in addition to the constant number of population
passes. `M` is not the visible-row count: filters or a much larger neighboring
tree can make a small tree's fringe wider. The width is a cost estimate; floating
square-root rounding does not change the exact integer partition semantics.

Row-dependent rules retain their direct-edge count; they cannot share a failure
set independent of application input. These proofs assume valid stored bounds
and depths and do not replace arbitrary-corruption validation. Native checks
cover dense on-path/off-path failures, rejecting fringes, clean paths and disjoint
branches. Iterator tuples and temporary relations are observed separately from
elapsed time; no claim of zero server memory or universal latency follows.

Independent nonrelational Doka Nearest candidates use the same coordinate
partitioning on both Left and Right. Two independent exact point relations
retain candidates in the lower endpoint's Left block or Right block. Both
fringes test strict containment. A third independent relation groups complete
Left/Right block pairs and retains their maximum Left; only pairs strictly
before the lower Left block and strictly after its Right block qualify.
These three regions cover every strict-containing candidate.

Candidates containing one lower endpoint form an ancestor chain. A candidate
in its Left fringe is nearer than every candidate in an earlier Left block.
A candidate in its Right fringe is nearer than every interior candidate,
whose Right belongs to a strictly later block. The exact nearest coordinate
is therefore `leftFringeMax ?? rightFringeMax ?? interiorMax`. NULL represents
absence; no key or coordinate is reserved. Native scope/tree/block joins
resolve the fringes, and a scope/tree/Left lookup resolves the actual owner.
Value and complete owner-to-lower path decisions run after coordinate selection;
neither rejection retries another owner. No caller anchor limits that selection.

The two-coordinate summary is not a quadratic block grid on valid laminar
bounds. Intervals are noncrossing chords; contracting consecutive coordinate
blocks preserves outerplanarity. With `K >= 2` blocks per tree there are at most
`2*K - 3` distinct non-loop block pairs and `K` same-block pairs. With one
block there is at most one pair. Each exact fringe has at most `W` candidate
coordinates. The logical lookup work per invocation is thus proportional to
`1 + M/W + W`, in addition to candidate preprocessing. Native plans must still
qualify grouping, temporary indexes and actual invocations: an optimizer can
evaluate a predicate before the caller's other filters. This is not a physical
read or total server-memory bound.

The candidate relations do not copy or group the caller's source. Upstream
filtering, paging, random ordering and duplicate occurrences remain on that
source. Dense controls include empty Left fringes, independent Right-fringe
and interior winners, rejection without farther fallback, and full forests.

These independent grouped candidate relations add preprocessing passes and
temporary storage, like the failure proof. They avoid scanning every candidate
for every lower endpoint on the qualified sparse and dense profiles. A visible
self candidate still takes precedence. Row-aware and query-bearing candidates
retain their correlated mapped Left DESC selection and projected value/path
decision. On valid ancestors that ordering agrees with structural depth.
An index-compatible expression alone does not prove which index the optimizer
chooses, when it evaluates projections, or how many subplan loops execute.

Native counters have different boundaries. MySQL TREE reports emitted iterator
rows times loops, supplemented by a repeated whole-prefix access guard.
MariaDB uses `r_index_rows` before index checks where available and retains
`r_rows` after those checks separately, each multiplied by its execution count.
See [MariaDB's counter definitions](https://mariadb.com/docs/server/reference/sql-statements/administrative-sql-statements/analyze-and-explain-statements/analyze-interpreting-rows-and-filtered-members).
A physical table scan may read foreign decoys once; it is distinct from
materializing those rows into an authorized failure set or repeating the scan
per occurrence. Native work fixtures therefore record both stored and visible
populations. MariaDB's terminal sort above a grouped temporary table can expose
its output; other shapes remain explicitly unknown. Its sort output is a
rounded average per invocation, not peak memory, as defined by the
[11.8.9 implementation](https://github.com/MariaDB/server/blob/mariadb-11.8.9/sql/sql_analyze_stmt.cc#L58-L62).

Inspect both selective and broad native plans. A materialized structural pair
relation can still have `anchors * descendants` rows before a payload join;
predicate pushdown on one medium profile does not establish pushdown for deep
overlap or another provider. Retained plan row counts, loops, temporary
relations and allocations qualify that tradeoff. Scalar results and zero CLR
entities are not claims of zero server memory or constant database work.

## Regression diagnosis

Actual-plan replay is a separate instrumented execution. The shared
`QueryPlanTestSupport.ExplainAsync` uses an explicit context command timeout
when configured; otherwise its raw diagnostic command has a 120-second
watchdog. It does not change EF's ordinary query timeout, result or native-work
budgets. A streamed result can finish while an instrumented execution exceeds
the ordinary first-response deadline, so replay duration is recorded separately.
MySQL replay also reads `SHOW WARNINGS` and rejects warning 1317: MySQL can
return a partial TREE after interruption, as shown by its
[interruption reporting path](https://github.com/mysql/mysql-server/blob/8.4/sql/sql_class.cc#L2038-L2061).
A nonempty plan is insufficient;
the existing complete-root cardinality and work assertions must still pass.
See [MySQL's EXPLAIN documentation](https://dev.mysql.com/doc/refman/8.4/en/explain.html).

Portable long-path proofs count children with one visible allowed direct
parent, retaining native key equality, consecutive depth, containment and
row-dependent rules. For row-independent long-path rules, SQL Server's form
fences the invalid children: their identity and interval points form an
uncorrelated relation behind an `ORDER BY ... OFFSET 0` boundary that references
no caller bound. Each path then asks for one point with
`upper.Left < Left <= lower.Left` and `Right >= lower.Right` through a scalar
`TOP(1)` lookup; in a valid nested set such a point exists exactly when the path
is incomplete. In the measured plans the points were completed once and the
scalar lookup stayed lazy and correlated: an `EXISTS` let SQL Server turn the
proof into an eager probe join beside nearest candidates and rebuild the points
for every row, and the former grouped failure summaries were recomputed for
every fact. MySQL/MariaDB retain their separately qualified
scalar-width form; row-dependent rules retain their exact per-occurrence count.

SQL Server selects the nearest strict ancestor in descending `Left` order.
For the required valid bounds/depth model, ancestors form one nested chain:
greater depth has strictly greater `Left`. Filtering that chain does not alter
this equivalence. The selected owner still precedes its value and complete-path
checks, with no fallback after rejection. This uses the existing coordinate-order
primitive and index order; it removes the separate depth-sort expression, without
guaranteeing a particular native access path. PostgreSQL retains the depth order
of its separately measured broad-payload correction.

Supervisor resolution separates missing/ambiguous origin markers from complete
unique-person evidence with `UNION ALL`. The evidence relation retains its
independent `DISTINCT` boundary and joins the grouped unique-person witnesses
through an inner join. The server still decides ambiguity, and an admitted
person retains every occurrence on that origin's path. No additional status
row is sent for a successful origin and the reader count is unchanged.

SQL Server's strict ancestor strategy drives each visible nonleaf owner into its
own source interval. A correlated `CROSS APPLY` selects the caller's sources
inside the owner's `Left` range, ordered by `Left` behind `OFFSET 0`. Strict
ancestors have no bounded range in any coordinate index, while each owner's
descendants form one `Left` range. In the measured plans the boundary kept the
apply correlated, so a plan compiled for one source no longer scanned every owner
again for each later source.
Owner and source remain mapped entities: owned auto-includes, collection
identifiers, caller occurrences and equal-bound owners are preserved without a
global owner window. Inclusive ancestors whose selection is an independent fact
query fence that selection behind a node-key `OFFSET 0` boundary, which the
measured plans completed once; SQL Server otherwise evaluated the fact `EXISTS` for every node of each selected anchor
subtree. Hierarchy-backed selections remain correlatable for later direction
changes. These SQL shapes do not prove physical seeks; native plans and the
unchanged capacity guards remain the acceptance criterion.

### SQL Server composition plans

The six public composition operations tag their SQL Server queries with the EF
tag `Doka.EntityFrameworkCore.NestedSet composition`. The adapter's command
interceptor appends `OPTION (OPTIMIZE FOR UNKNOWN, MAXDOP 1)` to reader, scalar
and non-query commands whose leading EF tag block carries that tag, once per
statement and before an optional terminator. Ordinary hierarchy reads,
mutations, untagged application queries and other adapters are unchanged.

SQL Server otherwise reuses the plan compiled for the first parameter values.
A plan built for one selected source repeated subtree and path work for every
later source, and fresh compiles still chose that per-row shape for small exact
estimates. `OPTIMIZE FOR UNKNOWN` plans with average selectivity instead of the
first sniffed values; in the measured capacity profiles this kept each
composition operator within its population-pass budget. Parallel nested loops
rebuilt an uncorrelated inner relation once per worker thread, so completed path
failures repeated with the core count; `MAXDOP 1` removes that per-worker
repetition. Neither hint fixes a physical plan or guarantees one-time
evaluation; the actual-work guards below remain the acceptance criterion.
Composition queries therefore give up parallel scans. Applications must not
append a second `OPTION` clause to tagged composition commands.

The hint applies to the whole tagged statement, including application
predicates. For a skewed application parameter, such as one source user with
1,000 memberships among many small tenants, average selectivity estimated a few
rows. SQL Server then joined those rows to a relation completed behind
`OFFSET 0` with nested loops and completed that relation again for every outer
row. The UserGroups sample's single-group supervisor rules therefore group one
marker per origin with that origin's witness occurrences instead of joining
origins to the witnesses.

The mixed-direction, deep-path and supervisor capacity profiles additionally
read SQL Server's actual Showplan counters. They sum `ActualRows` and reported
`ActualRowsRead` across each operator's threads, without multiplying by
`ActualExecutions`: these SQL Server counters are already cumulative. The
existing `ForPaths` allowance admits one population validation plus independently
required selected path evidence. Nearest-self checks require no edges, strict
nearest-parent checks require one, and full root paths use their exact chain
lengths. Correct final aggregates cannot conceal repeated population reads.
The [native counter controls](../tests/Doka.EntityFrameworkCore.NestedSet.Unit.Tests/Unit/Queries/Composition/CompositionSqlServerPlanWorkTests.cs)
include the observed 95,050-output/10,000,100-read adverse plan and malformed,
empty, parallel-thread and estimated-only evidence. These guards do not
establish that a changed SQL Server query has passed native execution.

PostgreSQL's nearest decision uses one depth-ordered owner projection rather
than two scalar-key selections and a subsequent owner lookup. This preserves
the original nearest-before-value/path contract and avoids a quadratic
broad-payload join. An inactive branch can still affect optimizer costs; command
operator work. An inactive branch can still affect optimizer costs; command
count, zero materialized entities and a small final aggregate do not detect
repeated fact scans. Native work guards therefore count emitted tuples and
rows rejected by join filters, multiplied by actual loops.

SQL Server fixture statistics are read from `sys.stats` for the exact mapped
table through a parameterized `OBJECT_ID` lookup. Each returned statistic is
updated with `FULLSCAN` in its own command, including automatic column
statistics. This avoids accumulating all independent refreshes under one
command deadline without sampling or changing the deadline. An individual
large scan can still exceed that deadline and must fail visibly. The
[Microsoft statement contract](https://learn.microsoft.com/en-us/sql/t-sql/statements/update-statistics-transact-sql)
defines the named-statistic and all-table forms. This is test setup outside the
measured query; it adds no library-managed production statistics updates.

1. Reproduce on the same controlled environment and stable source.
2. Compare package DLL hashes, runtime, engine/image, schema, application indexes,
   statistics, topology and selected occurrence counts.
3. Separate construction, parameter extraction, server execution, transport,
   materialization and complete-reader measurements.
4. Inspect command counts, actual plans, repeated loops, temporary cardinality
   and lock waits before interpreting elapsed time.
5. Confirm the full result bag, payload and hierarchy state with an independent
   oracle; a partial read or incomplete plan is not a qualified timing pair.
6. Repeat paired observations and retain every adverse or unknown result.

Do not weaken locks, visibility, validation, limits or required indexes to hide
an unexplained timing or allocation change.

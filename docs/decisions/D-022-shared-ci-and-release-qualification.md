---
id: D-022
status: implemented
date: 2026-12-09
decision-makers: ["Dominic Kalkbrenner"]
consulted: []
informed: ["@doka-labs/core-maintainers"]
scope: "Shared pull-request and release-candidate qualification jobs, test cells and candidate sealing"
supersedes: []
superseded-by: []
amends: [D-016, D-021]
amended-by: [D-023, D-024]
madr-version: "4.0.0"
doka-profile-version: "1.0"
---

# D-022 -- Qualify releases through the shared CI workflow

## Context and Problem Statement

The release candidate kept its own job matrix, a Python job mode for every
cell, a shared two-hour deadline and a local serial qualification. CI split the
shared MySQL/MariaDB provider project into five filtered cells, but that split
never reached the release matrix. The RC runner also accepted exactly one
unfiltered result per project, so it could not run the same cells.

For 10.1.0, CI finished in about 45 minutes while the release candidate needed
about 78 minutes before publication approval. Its single MySQL/MariaDB cell
alone ran 71.8 minutes; the five CI cells for the same project ran 9 to 24
minutes each. Two matrices had drifted, and the slower one gated releases.

Doka.EntityFrameworkCore.SafeMigrations already calls one reusable quality
workflow from both CI and its release candidate. The owner chose that model.

## Decision Drivers

- One definition of the qualification jobs for pull requests and releases.
- Release duration bounded by the slowest shared cell, not a release-only cell.
- Keep exact inspected packages, consumer and SBOM evidence, release-line
  identity, the sealed candidate format, attestation and publication guards.
- Remove release-only Python orchestration instead of extending it.
- Keep every executable test result complete, passing and free of repeats.

## Considered Options

- Shared quality workflow called by CI and the release candidate
- Release-only matrix with filtered partitions in the RC runner
- Separate MySQL and MariaDB test projects

## Decision Outcome

Chosen option: "Shared quality workflow called by CI and the release candidate",
because one called workflow removes the second matrix and gives the release
candidate exactly the pull-request jobs and their duration.

[The quality workflow](../../.github/workflows/ci.yml) is a
`workflow_call` workflow. [CI](../../.github/workflows/ci.yml) calls it without
inputs and keeps the stable `Repository qualification` gate. The
[release candidate](../../.github/workflows/release-candidate.yml) calls it with
the exact version and the frozen preflight line, then seals, attests and
publishes as before. GitHub reports called jobs as `Qualification / <job>`;
scheduled maintenance verifies those names from the exact workflow sources.

The shared build job restores the reviewed solution-project locks into owned copies,
builds the Release solution once with the selected version, packs each shipping
package once and inspects all primary and symbol archives. CI selects the source
version; the release candidate supplies its reviewed version and line. Package
consumers and SBOM generation download that immutable package artifact in every
run. Test and sample cells restore and build their own projects from the same
commit with locked restores. The shared MySQL/MariaDB project keeps its
complementary filtered cells; a contract test proves that the filters partition
the project. Functional capacity/scale cases remain required, while numerical
allocation measurements are absent from the job matrix. Unit qualification
keeps mandatory `CollectorSensitive` lifetime and covered complementary reports.
The same shared definition applies to PRs and RCs; neither caller launches
BenchmarkDotNet or applies numerical memory/timing thresholds.

[D-023](D-023-reproducible-engineering-contracts.md) extends reviewed lockfiles
to every solution project, including nonshipping qualification graphs. The
pack-only exact adapter dependency and immutable package handoff remain the
same; adopting that policy does not change the release publisher's authority.

Complete result verification requires a passing, non-skipped result for every
executable test project. Reports from one project may come from several cells,
but no test case may repeat across them. Every promised provider plan family
must exist in at least one cell, because partitioned cells can retain the same
plan name side by side. Coverage must reach all six shipping modules.

The release seal requires the preflight and the complete shared call to
succeed. It downloads the package, consumer, SBOM and current-attempt test
artifacts, restores the build identity of the same run and attempt, rechecks
package hashes, results, plans, coverage, consumers and SBOMs, and assembles the
existing candidate format unchanged. Release notes remain checked in preflight
and again while sealing.

The release-only job graph, TAR transport, runtime inventories, shared 7,200-second
deadline, local serial qualification and `eng/release-candidate.sh` are removed.
Job timeouts and a bounded per-process budget replace the shared deadline.

### Consequences

- Good, because the release candidate runs exactly the pull-request jobs; its qualification follows the slowest shared cell.
- Good, because release-only Python orchestration and its regressions shrink instead of growing for partitions.
- Bad, because test cells no longer execute the packed assemblies' compiled bytes; the binding is the same commit, the locked graph and archive inspection.
- Bad, because pull requests now depend on nuget.org consumer restores and the GitHub-hosted SBOM tool download.
- Bad, because no local complete qualification remains; only hosted runs qualify a candidate.

### Confirmation

Both callers use the shared quality workflow, and the candidate caller implements
the seal and attestation handoff. Hosted CI run 41447864717 passed on November 2.
The implementation is complete; the separate hosted RC confirmation below
remains an execution-evidence boundary rather than an unimplemented component.

- In a release-candidate run, the `qualification` job (the shared release qualification at the pinned doka-labs/workflows commit) must read the TRX results of every test project from the `test-results-*` artifacts and accept them only without a failed test, without the same result file twice and with skips only where the release policy accepts them and with a reason; a test project without results must fail the job before the `candidate` job seals. Repeated cases across the complementary cells are excluded by the trait filters below, not by this job.
- Run `eng/testing/test-provider.sh <target> <directory> functional` and `eng/testing/test-provider.sh <target> <directory> scale` for one MySQL-family target of `docker/compose.yml`. The two trait filters are complementary, so the two TRX reports together hold every test of the project exactly once.
- Pull-request CI must report `required / Required` success; the gate judges every job of `.github/workflows/ci.yml`, among them the test jobs that the release candidate calls with the same `tests-*.yml` workflows, the package consumer tests and the package check.
- Before the next release, dispatch the release-candidate workflow with `qualification-only: true`. Expect the shared jobs, a sealed candidate and attestation without the release-only matrix. This hosted confirmation is pending.

## Pros and Cons of the Options

### Shared quality workflow called by CI and the release candidate

- Good, because pull requests and releases cannot drift into different matrices or durations.
- Bad, because each cell builds its own test binaries instead of executing transported canonical bytes.

### Release-only matrix with filtered partitions in the RC runner

- Good, because the release candidate keeps testing the transported canonical compiled bytes.
- Bad, because it grows release-only Python partition logic and keeps two matrices that can drift again.

### Separate MySQL and MariaDB test projects

- Good, because the unchanged one-cell-per-project RC runner would receive two shorter cells.
- Bad, because it restructures the provider test project and still keeps two matrices.

## More Information

[D-016](D-016-release-candidate-evidence-and-publication.md) keeps its chosen
option: qualification still produces one immutable, inspected candidate before
guarded publication. This record replaces how that qualification runs.
[D-021](D-021-release-lines-and-monotonic-publication.md) keeps every
release-line rule; only its retained shared deadline is replaced by job
timeouts and the per-process budget.

### Re-evaluation Triggers

- A shared cell exceeds its job timeout, or a release needs a check that pull-request CI cannot run.
- GitHub changes how called workflows report job names, the caller context or artifact visibility.
- A defect is traced to a difference between per-cell test builds and the packed assemblies.

### Decision History

- 2026-10-30: Decision recorded with status proposed.
- 2026-10-30: Status changed from proposed to accepted.
- 2026-10-30: After the 10.1.0 release candidate waited on its single 71.8-minute MySQL/MariaDB cell, the owner chose the SafeMigrations model, consumer and SBOM checks in every pull request, and removal of the local complete qualification.
- 2026-11-03: Status changed from accepted to implemented.
- 2026-11-03: Reconciled status with both shared-workflow callers, candidate sealing/attestation wiring and successful hosted CI run 41447864717. A complete hosted RC execution of this arrangement remains pending and is not inferred from the earlier 10.1.0 RC. No historical approval date or publication evidence is added.

- 2026-11-19: Adopted last-update metadata dates; the original recording, acceptance, and implementation events remain unchanged.

- 2026-11-19: D-023 amended current maintenance rules; existing decision and approval history are preserved.

- 2026-11-21: Applied the owner's complete numerical-measurement separation to the shared caller contract. Functional provider capacity/scale cells and required lifetime/coverage completeness remain blocking; explicitly selected BenchmarkDotNet observations do not gate PRs or RCs. This records the current contract, not a new hosted qualification.
- 2026-12-08: D-024 amended this decision: the checks, the release path and the decision index moved to the shared workflows, the tests and `docker/compose.yml`; links to removed tooling were replaced by their paths.
- 2026-12-09: Updated the result, partition and pull-request checks in Confirmation to the shared qualification job and `eng/testing/test-provider.sh` after D-024 removed `eng/tests` and `eng/release`, and relabeled the CI workflow link in Implementation References, which named the removed shared quality workflow; the decision is unchanged.

### Implementation References

- [CI workflow, the pull-request caller](../../.github/workflows/ci.yml)
- [Release-candidate caller and seal](../../.github/workflows/release-candidate.yml)
- Shared build and seal runner (`eng/release/qualification.py`, removed under D-024)
- Maintenance producer inventory (`eng/release/maintenance.py`, removed under D-024)
- Seal regressions (`eng/tests/test_release_seal.py`, removed under D-024)
- Workflow contracts (`eng/tests/test_release_contracts.py`, removed under D-024)
- [Release contract](../release-process.md)

### Sources

- [GitHub reusable workflows and the caller context](https://docs.github.com/en/actions/reference/workflows-and-actions/reusable-workflows) (primary source; retrieved 2026-10-30)
- [Release candidate 10.1.0 run](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/actions/runs/41014625971) (primary source; retrieved 2026-10-30)
- [CI run with five MySQL/MariaDB cells](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/actions/runs/41009240640) (primary source; retrieved 2026-10-30)
- [Successful shared-workflow CI run](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/actions/runs/41447864717) (primary source; retrieved 2026-11-03)

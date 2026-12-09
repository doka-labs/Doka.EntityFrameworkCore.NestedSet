---
id: D-024
status: implemented
date: 2026-12-09
decision-makers: ["Dominic Kalkbrenner"]
consulted: []
informed: ["@doka-labs/core-maintainers"]
scope: "Where the checks of a pull request, the release qualification, the publication, the decision records and the product checks of the packages live"
supersedes: [D-014, D-017]
superseded-by: []
amends: [D-001, D-013, D-016, D-021, D-022, D-023]
amended-by: []
madr-version: "4.0.0"
doka-profile-version: "1.0"
---

# D-024 -- Run verification and releases through the shared workflows

## Context and Problem Statement

D-016, D-021 and D-022 were implemented with tooling this repository owned:
Python modules for release qualification, sealing, publication, release lines,
maintenance runs and coverage, a reusable quality workflow, shell gates for
package consumers and SBOMs, and tests for all of them. D-017 and D-023 added
a repository validator and a hand-kept index for the decision records. D-014
kept the database image pins in a Dockerfile of `FROM` stages, and D-013 split
the database tests into one project per provider plus separate projects for
ordinary migrations and SafeMigrations. The sibling repositories of the
organization need the same checks and the same release path, and each carried
its own variant.

The organization now maintains reusable workflows and their tools in
`doka-labs/workflows`. This repository calls them at one pinned commit for
code style, workflow lint, dependency audit and review, decision records, the
architecture document, the coverage gate, the package check, the API
reference, the release policy, the release lines, the qualification, the
release candidate and the publication.

Which parts of the tooling stay in the repository, where do the product checks
of the removed scripts run, and how are the tests and image pins organized so
that the shared workflows can run them?

## Decision Drivers

- A check that every repository of the organization needs should exist once.
- A release line must be checked with the tool version its workflows pin.
- A check of the product should appear in the test results, fail on its own
  and run with the same command as every other test.
- A contributor should need no software beyond the SDK, Docker and Bash for
  the local test runs.
- One file should pin every database image, without images that are built
  locally and left behind.

## Considered Options

- Call the shared workflows and run the product checks as tests
- Call the shared workflows and keep the product check scripts
- Keep the repository-owned tooling as decided in D-016, D-021 and D-022

## Decision Outcome

Chosen option: "Call the shared workflows and run the product checks as
tests", because the shared workflows cover the common checks and the release
path, and a product check that is a test reports its result where every other
result is read.

The repository keeps the test projects, the two scripts under `eng/testing/`
that run them, `eng/pre-tag-check.sh`, which fetches the shared tools at the
pinned commit, and the consumer projects under `eng/package-consumer/` that
the package consumer tests build. `.github/release-policy.json`
holds the repository's values for the shared tools, and
`.github/coverage-policy.json` its coverage thresholds.

The test layout follows from the same driver. Each provider test project
holds the ordinary migration and SafeMigrations cases of its provider; the
shared database cases, including the former cross-provider migration cases,
live in the library `Doka.EntityFrameworkCore.NestedSet.Specification`
without a provider and without Testcontainers. The package consumer checks
are the test project `Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests`,
which builds consumers against the packed packages, and every sample runs in
the same process in `Doka.EntityFrameworkCore.NestedSet.Samples.Tests`. Tests
run on the Microsoft Testing Platform and measure coverage with `coverlet.MTP`;
the collector-sensitive lifetime tests run without coverage.

`docker/compose.yml` pins every database image by tag and index digest as an
`image:` of a service whose name is the test target; the fixtures, the
benchmarks and the test scripts read the pins from it. The Dockerfile of
`FROM` stages and the provisioning script of the developer services are
removed. The services have no profiles: a developer starts one by its name,
and `docker compose down --volumes` removes every container and volume of the
project. The tests still start their own servers through Testcontainers and
only read the pins.

Removed are the repository-owned release, publication, coverage, SBOM and
package consumer tools with their tests, the reusable quality workflow and
the release-line maintenance workflow, the decision record validator, and the
inactive line `preview/11.x`. The line `maintenance/10.x` stays registered as
inactive until `main` carries package major 11.

The decision records are checked by the shared `madr-check` workflow, and its
generated `index.md` and `index.json` replace the hand-kept index of D-023.

### Consequences

- Good, because one implementation of the common checks and of the release
  path serves every repository of the organization.
- Good, because each release line checks with the tool version it pins.
- Good, because the package consumers and the samples report their results as
  ordinary tests in every run.
- Good, because the local test runs need no Python; only the pre-tag check of
  a maintainer runs the Python tools of the shared workflows.
- Bad, because a change to a shared check needs a release of the shared
  workflows before this repository can use it.
- Bad, because each provider test project now also runs the migration and
  SafeMigrations cases of its provider and takes longer.
- Bad, because the decisions D-013, D-016, D-021, D-022 and D-023 describe
  tooling that no longer exists in this repository; their decisions on what
  is verified remain, their implementation sections are history.

### Confirmation

- Every `uses: doka-labs/workflows/...` line under `.github/workflows/` pins
  the same full commit, `c058ea5287aa5def6821c0a170a228fa7ad4de84` (v0.10.0).
- `./eng/testing/test.sh` passes without the removed tools.
- `./eng/testing/test-provider.sh` passes for every target of
  `docker/compose.yml`: `mysql84`, `mariadb118`, `mariadb123`, `postgres17`
  and `sqlserver2022`; the SQL Server target only on an x64 host.
- `docker compose -f docker/compose.yml config --quiet` exits 0, and
  `grep -nE '^\s*(profiles|build):' docker/compose.yml` prints nothing.
  `DatabaseImageManifestTests` in `./eng/testing/test.sh unit` pass: every
  target resolves a tagged index digest from the embedded file, and an
  unknown target or an unpinned version is rejected.
- The package consumer tests pass against packages packed from the tree.
- The `madr-check` image that `decision-records.yml` pins reports no finding
  for `validate --profile doka docs/decisions` and
  `index check --profile doka docs/decisions`.
- `eng/pre-tag-check.sh` passes for the version to release.

## Pros and Cons of the Options

### Call the shared workflows and run the product checks as tests

- Good, because nothing is implemented twice.
- Good, because a failed product check names its test instead of a line of a
  script log.
- Bad, because the test projects take longer to run.

### Call the shared workflows and keep the product check scripts

- Good, because the test projects stay as fast as before.
- Bad, because the results of the scripts stay outside the test results and
  the coverage of the release qualification.
- Bad, because the scripts need their own tests against stand-ins for
  `dotnet` and `docker`.

### Keep the repository-owned tooling as decided in D-016, D-021 and D-022

- Good, because the repository does not depend on another repository for its
  release.
- Bad, because every sibling repository repeats the same tooling.
- Bad, because a maintenance line cannot check with a tool version of its own.

## More Information

This decision amends D-001, D-013, D-016, D-021, D-022 and D-023: what they
decide about the document format, provider-owned test projects, immutable
candidates, release lines and shared qualification stays decided; where it is
implemented moves to the shared workflows and the test projects, and the
decision index is generated instead of kept by hand.

This decision supersedes
[D-014](D-014-shared-database-images-and-developer-compose.md) and
[D-017](D-017-madr-profile-and-decision-validation.md), because the options
they chose no longer exist. D-014 kept the image pins in Docker build stages
that Compose built through `build.target` and a profile per service;
`docker/compose.yml` with one `image:` per service and no profiles replaces
it. D-017 chose a repository validator with indexes derived from the
metadata; the shared `madr-check` workflow replaces it.

### Re-evaluation Triggers

- Re-evaluate when a release fails because of a defect in the shared workflows
  that this repository cannot work around by pinning.
- Re-evaluate the place of the migration and SafeMigrations cases when a
  provider test project becomes too slow for the pull request checks.

### Decision History

- 2026-12-08: Decision recorded with status implemented.
- 2026-12-09: Now supersedes D-014 and D-017 instead of amending them, because their chosen options no longer exist; the amendments of D-001, D-013, D-016, D-021, D-022 and D-023 are unchanged. Recorded that the Compose services have no profiles and that the tests only read the pins, with a Confirmation check and the image reader and its regressions as references.

### Implementation References

- [CI workflow](../../.github/workflows/ci.yml)
- [Release candidate workflow](../../.github/workflows/release-candidate.yml)
- [Release lines workflow](../../.github/workflows/release-lines.yml)
- [Maintenance workflow](../../.github/workflows/maintenance.yml)
- [Release policy](../../.github/release-policy.json)
- [Coverage policy](../../.github/coverage-policy.json)
- [Pre-tag check](../../eng/pre-tag-check.sh)
- [Repository test script](../../eng/testing/test.sh)
- [Provider test script](../../eng/testing/test-provider.sh)
- [Database image pins](../../docker/compose.yml)
- [Embedded image reader](../../tests/Shared/Database/DatabaseTestTargets.cs)
- [Image pin regressions](../../tests/Doka.EntityFrameworkCore.NestedSet.Unit.Tests/Unit/Providers/DatabaseImageManifestTests.cs)
- [Shared database cases](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification)
- [Package consumer tests](../../tests/Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests)
- [Package consumer projects](../../eng/package-consumer)
- [Sample tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Samples.Tests)

### Sources

- No external sources; repository evidence only.

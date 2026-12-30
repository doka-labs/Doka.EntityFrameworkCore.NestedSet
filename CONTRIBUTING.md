# Contributing

General contribution rules are in the [Doka Labs contributing guide](https://github.com/doka-labs/.github/blob/main/CONTRIBUTING.md).
This file adds what applies to Doka.EntityFrameworkCore.NestedSet only.

## Prerequisites

- The exact [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
  pinned in [`global.json`](global.json)
- [Docker](https://docs.docker.com/get-docker/), required for the MySQL,
  MariaDB, PostgreSQL and SQL Server tests; the SQLite tests run in the
  process
- Bash, which the test scripts use
- Access to nuget.org; the package consumer tests restore from it into an
  empty packages folder

`Doka.EntityFrameworkCore.MySql` and the SafeMigrations packages are consumed
as packages from nuget.org. Do not add a project reference to their
repositories: the adapters are verified against the real package boundary.

Do not include production data, credentials, connection strings or real
tenant, user or node identifiers in issues, pull requests or test fixtures.

## Build

```bash
dotnet build Doka.EntityFrameworkCore.NestedSet.slnx
```

Expected: `Build succeeded.` with `0 Warning(s)` and `0 Error(s)`.

Compiler, analyzer and formatting diagnostics must remain warning-free.

Shared compiler, audit, output and version settings live in
`Directory.Build.props`. Package metadata, XML documentation, symbols and the
public API analyzers live in `src/Directory.Build.props`, which imports the
root settings. `tests`, `benchmarks`, `samples` and `eng` import the root and
add only the defaults of their role. Every project has a committed
`packages.lock.json`; review every changed lock file of a dependency change.
CI builds restore the lock files in locked mode.

## Tests

The repository tests outside the database adapters run with:

```bash
./eng/testing/test.sh
```

Expected: a summary per test project with `failed: 0`, and exit code 0.

Without an argument the script runs the core, unit, benchmark,
sample, SQLite and package consumer tests in Release; the arguments `core`,
`unit`, `benchmarks`, `samples`, `sqlite` and `package-consumer` select single
projects. The sample tests also run each sample on the MariaDB container it
starts through Docker. It writes TRX results and coverage
reports to `artifacts/coverage`, or to the directory in
`NESTEDSET_TEST_RESULTS_DIR`. The `Category=CollectorSensitive` unit tests
observe garbage-collector lifetimes and run without coverage instrumentation.

The tests of a database adapter, with its migration and SafeMigrations cases,
run against one pinned server of `docker/compose.yml`:

```bash
./eng/testing/test-provider.sh mariadb123 artifacts/providers/mariadb123
```

Expected: a summary of the provider test project with `failed: 0`, and exit
code 0.

The targets are the services of `docker/compose.yml`: `mysql84`, `mysql97`,
`mariadb1011`, `mariadb114`, `mariadb118`, `mariadb123`, `postgres15` to
`postgres19`, `sqlserver2019`, `sqlserver2022` and `sqlserver2025`. The optional third argument `functional` leaves out the
capacity and scale cases (trait `Lane=Scale`), and `scale` runs only those;
the default `all` runs both. The test assembly starts the server in a
container on a dynamic port, gives every test class its own database and
removes the container at the end. No database needs to run before the
command starts. A plain `dotnet test` of the MySQL test project uses MariaDB
12.3.

SQL Server runs only on an x64 host. On another architecture its live tests
are skipped; a skipped test is not evidence, and the SQL Server job of the CI
must pass without a skipped test.

The capacity cases read ten million nodes and import and repair one million;
they need Docker memory and time. In Rider, set **Skip tests from categories**
to `Capacity` in the personal settings layer for everyday runs, and run the
**Capacity** category node on its own when they are needed.

A rollback, retry or concurrency scenario may contain several operations in
Act when their order is the contract; do not split it into tests that depend
on each other. Coordinate concurrent writers with barriers, never with sleeps.

Shared database cases are abstract classes in
`tests/Doka.EntityFrameworkCore.NestedSet.Specification`; each provider test
project runs them through its own concrete class. A case that applies to one
provider only stays in that provider's project.

Elapsed times are information only. No test may assert a duration or an
allocation count; measure those with the benchmarks, see
[Benchmarks](benchmarks/README.md).

`docker/compose.yml` is the one place that pins a database image, by tag and
index digest. When changing a pin, verify `repository@sha256:digest` with
`docker manifest inspect`, without the tag: with a tag the command follows the
tag first, and a republished tag would reject a pin that is still valid.

## Required engineering gates

The required check `required / Required` judges these jobs of
`.github/workflows/ci.yml`; `dependency-review / Review` is required as well.
Both start once a pull request is ready for review: a draft runs neither, and
marking it ready starts them without a push. The commands reproduce the jobs
locally from the repository root.

A pull request that changes only documents listed in
`.github/change-scope.json` skips the test, coverage and package jobs. Tests
check the packages, not the documents: no test may read a file under `docs/`
or one of the listed root documents.

| Gate | Local command |
| --- | --- |
| Code style | `dotnet format Doka.EntityFrameworkCore.NestedSet.slnx style --severity warn --verify-no-changes --no-restore` and `dotnet format Doka.EntityFrameworkCore.NestedSet.slnx style --diagnostics IDE0005 --severity hidden --verify-no-changes --no-restore` |
| Repository tests | `./eng/testing/test.sh` |
| Provider tests | `./eng/testing/test-provider.sh <target> artifacts/providers/<target>` for each of the five targets |
| Coverage | after the test commands, from a checkout of `doka-labs/workflows`: `python3 -I tools/coverage/coverage.py --reports /path/to/Doka.EntityFrameworkCore.NestedSet/artifacts --policy /path/to/Doka.EntityFrameworkCore.NestedSet/.github/coverage-policy.json --release-policy /path/to/Doka.EntityFrameworkCore.NestedSet/.github/release-policy.json` |
| Decision records | `docker run --rm --network none --volume "${PWD}:/work:ro" ghcr.io/kdominic89/madr-check@sha256:9a43142724a448422d145a1695ff6adbbb7a9fab665a70c2c62b37ed727ab854 validate --profile doka docs/decisions` |
| Architecture document | after a restore of the solution: `docker run --rm --network none --volume "${PWD}:${PWD}:ro" --volume "${HOME}/.nuget/packages:${HOME}/.nuget/packages:ro" --workdir "${PWD}" ghcr.io/kdominic89/as-built-dotnet@sha256:88bbc7c38b970c9100a648435a6a383044885f0ea81ebef22d3cf98736e99ffd check docs/architecture.md`; with `write` instead of `check` and a writable mount of the checkout, it updates the blocks it owns |
| Dependency review | after pushing the branch: `gh api "repos/doka-labs/Doka.EntityFrameworkCore.NestedSet/dependency-graph/compare/main...$(git rev-parse HEAD)" --jq '[.[] \| select(.vulnerabilities \| length > 0) \| .name]'`; expected `[]`, and every added package has a license the review allows |
| Release policy | from a checkout of `doka-labs/workflows` next to this one: `python3 -E -s -m tools.release_lines check --root ../Doka.EntityFrameworkCore.NestedSet --line refs/heads/main` |
| Workflow lint | `actionlint`, `zizmor --offline --persona=regular .github/workflows` and `shellcheck --severity=warning --external-sources $(git ls-files '*.sh')` |
| Pack and package check | `dotnet pack src/<package>/<package>.csproj --configuration Release` for each of the six projects under `src/`; the package check itself runs only in CI |

Follow `.editorconfig` without running `dotnet format whitespace`; the two
style commands above only verify.

## Product rules

- Keep the package boundaries: `Doka.NestedSet` references no EF Core, the
  common EF package references no database provider, and no adapter
  references another. `docs/architecture.md` states these boundaries, and the
  architecture document check holds them against the code.
- An adapter uses internal members of the common EF package and depends on
  exactly its version; update all six packages together.
- Ordinary EF Core migrations are the baseline for every provider.
  SafeMigrations cases extend the provider tests; no shipped package depends
  on SafeMigrations. Do not add legacy expectations, compatibility skips or
  weaker assertions to make an optional case pass.
- Pomelo is not a supported provider; MySQL and MariaDB cases run with
  `Doka.EntityFrameworkCore.MySql` only. Do not treat a run against MariaDB as
  evidence for MySQL.
- Fix a defect through the existing public contracts. An unavoidable addition
  to the public API needs shown necessity, reviewed alternatives and
  agreement before it is implemented. Update `PublicAPI.Unshipped.txt`, the
  XML documentation and the changelog with every change of the public API.
- Add no configuration value, flag or public member without a consumer in the
  code.
- Keep every query and mutation inside its complete Scope and TreeId, keep
  runtime values as parameters and take identifiers from the finalized EF
  model.
- Never put keys, Scope or TreeId values, names, SQL or payload into
  telemetry tags.
- Every owned asynchronous method, interface member, local function and
  callback takes a required `CancellationToken cancellationToken` as its last
  parameter and forwards the token it received; `CancellationToken.None` is
  chosen only at a root that has no cancellation source. Overrides of EF Core
  and .NET keep the signatures of their framework. Rollback, disposal and
  cleanup that must finish after a cancellation do not take the canceled
  token.
- Keep samples and fixtures synthetic; their business rules, such as reports,
  supervisor selection and roles, stay application code and do not become
  library APIs.

A change of a mutation, query or ordering path needs positive, rejection and
boundary cases on every database, the rollback and cancellation cases its
contract requires, and the command and row assertions of the affected
operation. A migration change needs real empty and upgrade databases with
schema, data and history checks.

A change of the behavior of a database engine or of a dependency names its
primary source and has a regression test for the accepted and for the
rejected case.

Material architectural choices are recorded as a decision record; start from
the [template](docs/decisions/adr-template.md) and follow the
[profile](docs/decisions/MADR-PROFILE.md).

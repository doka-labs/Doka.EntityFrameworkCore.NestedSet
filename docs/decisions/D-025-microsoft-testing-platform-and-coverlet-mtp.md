---
id: D-025
status: implemented
date: 2026-12-09
decision-makers: ["Dominic Kalkbrenner"]
consulted: []
informed: ["@doka-labs/core-maintainers"]
scope: "Test runner and coverage tool of every test project and release line"
supersedes: []
superseded-by: []
amends: [D-013, D-023]
amended-by: []
madr-version: "4.0.0"
doka-profile-version: "1.0"
---

# D-025 -- Test on the Microsoft Testing Platform with coverlet.MTP

## Context and Problem Statement

[D-013](D-013-provider-owned-integration-test-projects.md) and
[D-023](D-023-reproducible-engineering-contracts.md) kept the VSTest runner
with Microsoft Test SDK and Code Coverage 18.12.0. The Unit tests ran in two
complementary selections: `Category=CollectorSensitive` without coverage,
because D-013 records that the released-registration lifetime control fails
under Code Coverage 18.12.0 instrumentation, and every other test with
coverage.

[D-024](D-024-shared-workflows-replace-repository-tooling.md) moved CI and
the release to the shared workflows of `doka-labs/workflows`. Their release
qualification reads the TRX results of every test project, and their coverage
gate merges Cobertura reports and holds them to the thresholds and critical
classes of `.github/coverage-policy.json`. The workflows document that the
coverage tools of the Doka repositories write different reports, so the
thresholds and class names of a policy hold for one tool only.

Which test runner and which coverage tool do the test projects use, so that
every release line measures with the same tool and the shared workflows read
its results?

## Decision Drivers

- One coverage tool for every release line, because the thresholds and class
  names of the coverage policy hold for one tool only.
- Reports in the forms the shared release qualification and coverage gate
  read: xUnit TRX per test project and Cobertura per coverage run.
- A test tool under an open-source license whose source can be inspected
  when it affects a test result, as the collector retention of D-013 did.
- The `CollectorSensitive` lifetime controls observe the garbage collector
  without coverage instrumentation; every other test is measured.
- One command per test selection that runs the same way locally and in CI.

## Considered Options

- Keep VSTest with Microsoft Code Coverage
- xunit.v3 on the Microsoft Testing Platform with coverlet.MTP
- xunit.v3 on the Microsoft Testing Platform with Microsoft.Testing.Extensions.CodeCoverage

## Decision Outcome

Chosen option: "xunit.v3 on the Microsoft Testing Platform with
coverlet.MTP", because it gives every line one coverage tool under the MIT
license with its source available, and it writes the xUnit TRX and Cobertura
reports the shared workflows read.

`global.json` selects `Microsoft.Testing.Platform` as the test runner. Every
test application references `xunit.v3` and `coverlet.MTP` through
`tests/Directory.Build.props`, with the versions in `Directory.Packages.props`.
`tests/Shared/testconfig.json` holds only `platformOptions.Coverlet`: the
product assemblies to include, the attribute exclusions and the Cobertura
format; coverage starts only with `--coverlet`. `eng/testing/test.sh` and
`eng/testing/test-provider.sh` run each test project with `dotnet test`,
`--report-xunit-trx` and, where measured, `--coverlet` with a file prefix per
run. No script starts tests with `--collect` or `--logger`.

The Unit selections stay complementary: `--filter-not-trait
"Category=CollectorSensitive"` runs with coverage and writes `unit.trx`;
`--filter-trait "Category=CollectorSensitive"` runs without coverage and
writes `unit-collector-sensitive.trx`. The package consumer tests run without
coverage because they load no product assembly in their own process.

This decision amends D-013 and D-023 in the runner and the coverage tool
only. Provider-owned test projects, the complementary lifetime selection and
the product assertions remain as they decide. `Microsoft.NET.Test.Sdk` and
`xunit.runner.visualstudio` stay referenced for IDE runners that use VSTest;
they bring `Microsoft.CodeCoverage` into the lockfiles as a transitive
package, which no test script activates.

### Consequences

- Good, because the coverage policy holds for the one tool every line uses.
- Good, because the shared qualification and coverage gate read the reports
  the test scripts write, without renaming or conversion.
- Good, because coverlet's source is public, so a coverage effect on a test
  result can be traced in the tool itself.
- Bad, because the coverage numbers of `.github/coverage-policy.json` are
  coverlet numbers and are not comparable with the earlier Code Coverage
  results; a change of tool needs new thresholds.
- Bad, because coverlet.MTP 10.1.1 instrumentation retains collectible
  modules: under `--coverlet`, one of the seven `CollectorSensitive` controls
  fails, so these controls still contribute no coverage.
- Neutral, because `Microsoft.CodeCoverage` remains in the restored graph
  through `Microsoft.NET.Test.Sdk` for IDE runners.

### Confirmation

Performed on 2026-12-09 while recording this decision:

- `grep -nE 'Include="(coverlet[^"]*|Microsoft\.CodeCoverage|Microsoft\.Testing\.Extensions\.CodeCoverage|xunit|xunit\.v3)"' Directory.Packages.props tests/Directory.Build.props`
  printed exactly the `coverlet.MTP` and `xunit.v3` entries of both files; no
  `coverlet.collector`, `Microsoft.CodeCoverage`,
  `Microsoft.Testing.Extensions.CodeCoverage` or xUnit 2 reference.
- `grep -rnE -- '--collect|--logger|coverage\.trx|lifetime\.trx' eng .github`
  printed nothing, and `global.json` names `Microsoft.Testing.Platform` as
  `test.runner`.
- `NESTEDSET_TEST_RESULTS_DIR=<scratch directory> ./eng/testing/test.sh nonsense`
  printed the list of known suites and exited 2 before any build.
- `./eng/testing/test.sh all` passed both Unit selections: `unit.trx` counted
  6785 passed of 6785, `unit-collector-sensitive.trx` 7 passed of 7, and one
  Cobertura report `unit-*.coverage.cobertura.*.xml` was written for the
  covered selection only.
  `Construct_RegistrationLifetime_ControlsRunWithoutCoverage` passed, so the
  lifetime controls stay in the uninstrumented selection.
- `dotnet test --project tests/Doka.EntityFrameworkCore.NestedSet.Unit.Tests --configuration Release --coverlet --filter-trait "Category=CollectorSensitive"`
  exited 2 with 6 of 7 passed:
  `UseNestedSets_CollectibleAdapterRegistration_DoesNotRetainAdapter` found
  the adapter instance and its collectible `AssemblyLoadContext` still alive.

Not run while recording this decision: the release-candidate `qualification`
job must accept the TRX results of every test project. The `coverage` job of
the pull request run accepted the Cobertura reports against
`.github/coverage-policy.json`.

## Pros and Cons of the Options

### Keep VSTest with Microsoft Code Coverage

- Good, because D-013 already records its lifetime and coverage behavior for
  18.12.0.
- Good, because the shared release qualification also reads TRX written under
  VSTest.
- Bad, because its coverage engine is closed source, so the unloading failure
  D-013 records cannot be traced in the tool.
- Bad, because the shared workflows measured a different branch count and
  nested-class naming for Microsoft.CodeCoverage than for coverlet on the same
  probe, so a line on this tool could not share coverage thresholds with a
  line on coverlet.

### xunit.v3 on the Microsoft Testing Platform with coverlet.MTP

- Good, because coverlet.MTP is MIT-licensed with its source on GitHub.
- Good, because its Cobertura file names, including the `--coverlet-file-prefix`
  form, are the forms the shared coverage gate reads.
- Good, because settings under `platformOptions.Coverlet` are authoritative,
  so no exclusion is added from package names without notice.
- Bad, because IDE discovery, collectible lifetime and coverage under the new
  runner must be qualified again rather than inferred from VSTest results.

### xunit.v3 on the Microsoft Testing Platform with Microsoft.Testing.Extensions.CodeCoverage

- Good, because Microsoft maintains it as the coverage extension of the
  Microsoft Testing Platform.
- Bad, because it is licensed under the Microsoft .NET Library license, is
  closed source, and the license states that its data collection can be
  turned off in many scenarios but not all.
- Bad, because it would leave this repository with a coverage tool other than
  the coverlet that the shared workflows document for the Microsoft Testing
  Platform.

## More Information

The Unit selections and the reasons for the uninstrumented lifetime controls
are described in the
[performance guide](../performance.md#allocation-measurement-and-unicode-counting).
The test scripts are the one place that start tests; CI calls them through
the run-tests action.

### Re-evaluation Triggers

- A coverlet.MTP release lets all `CollectorSensitive` controls pass with
  instrumentation, or a test needs unloading under coverage.
- coverlet.MTP changes how it treats `platformOptions.Coverlet` or how it
  names its reports.
- The shared workflows stop reading xUnit TRX or Cobertura reports in the
  forms these scripts write, or a release line needs another runner.
- xUnit or the IDE changes discovery under the Microsoft Testing Platform so
  that IDE and command-line discovery differ.

### Decision History

- 2026-12-09: Decision recorded with status implemented.

### Implementation References

- [Test runner selection](../../global.json)
- [Shared test tooling and coverage configuration](../../tests/Directory.Build.props)
- [Central package versions](../../Directory.Packages.props)
- [Coverage settings](../../tests/Shared/testconfig.json)
- [Repository test script](../../eng/testing/test.sh)
- [Provider test script](../../eng/testing/test-provider.sh)
- [CI test action](../../.github/actions/run-tests/action.yml)
- [Unit test workflow](../../.github/workflows/tests-unit.yml)
- [Coverage policy](../../.github/coverage-policy.json)
- [Collector-sensitive collection](../../tests/Doka.EntityFrameworkCore.NestedSet.Unit.Tests/Infrastructure/CollectorSensitiveLifetimeIsolation.cs)
- [Lifetime selection guards](../../tests/Doka.EntityFrameworkCore.NestedSet.Unit.Tests/Unit/Providers/ProviderFixtureIsolationTests.cs)

### Sources

- [coverlet.MTP 10.1.1 package and MIT license](https://www.nuget.org/packages/coverlet.MTP/10.1.1) (primary source; retrieved 2026-12-09)
- [coverlet.MTP 10.1.1 integration guide](https://github.com/coverlet-coverage/coverlet/blob/v10.1.1/Documentation/Coverlet.MTP.Integration.md) (primary source; retrieved 2026-12-09)
- [Microsoft.Testing.Extensions.CodeCoverage 18.12.0 license](https://www.nuget.org/packages/Microsoft.Testing.Extensions.CodeCoverage/18.12.0/License) (primary source; retrieved 2026-12-09) shows the Microsoft .NET Library license and its data collection clause.
- [Microsoft code coverage tools](https://github.com/microsoft/codecoverage) (primary source; retrieved 2026-12-09) states that the code coverage functionality is closed source.
- [xUnit.net on the Microsoft Testing Platform](https://xunit.net/docs/getting-started/v3/microsoft-testing-platform) (primary source; retrieved 2026-12-09) documents `--report-xunit-trx` and the trait filters.
- [doka-labs/workflows v0.10.0 release lines and coverage gate](https://github.com/doka-labs/workflows/blob/c058ea5287aa5def6821c0a170a228fa7ad4de84/docs/workflows/release-lines.md) (primary source; retrieved 2026-12-09) documents the report names the coverage gate reads and the measured differences between coverlet and Microsoft.CodeCoverage.

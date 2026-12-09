# Secure development

## Review the boundary that changed

A pull request that changes a trust boundary of the
[security design](security-design.md#trust-boundaries) updates the threats,
controls and assurance cases there and the invariants in
[SECURITY.md](../../SECURITY.md) in the same pull request; the review checks
that the controls still hold. Every pull request needs one approval and
resolved review threads under the ruleset `main` before it can be merged.

A fix of a security or correctness defect reproduces the cause with synthetic
input, adds a test that fails on the old behavior and one for the legitimate
case on every affected database, and corrects the owning code; it does not
suppress a diagnostic, loosen a guard or lower a threshold.

## Developer knowledge

The [contributing guide](../../CONTRIBUTING.md) lists the product rules, the
[architecture decisions](../decisions/README.md) record the reasons behind
each contract, and the security design names the threats a change must keep
in mind: cross-Scope exposure, SQL injection, concurrency corruption, callback
changes after validation, unbounded resource use, secret leakage in
telemetry and compromise of dependencies or publication.

## Input validation

| Untrusted input | Where it is checked | Evidence |
| --- | --- | --- |
| Scope, TreeId and node key values of a request | the identity guard checks the provider representation of each value against the mapped maximum length before any registry command and rejects malformed surrogate pairs; the values stay parameters | [identity length tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Unit.Tests/Unit/Execution/UnicodeIdentityLengthTests.cs) |
| Detached branches of a bulk import: entities, keys, adjacency and tree identities | the whole input is validated before database work; repeated entities, assigned key collisions, cross-tree references and invalid geometry are rejected with `InvalidImport` | [bulk input tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/BulkImport/BulkInputTests.cs), [stage guard tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/BulkImport/BulkStageGuardTests.cs) |
| Changes to tracked entities and save callbacks | the save guard compares structural roles with their captured state and rejects unplanned Parent, bounds, depth, position, Scope or TreeId changes before SQL | [save guard tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/SaveChanges) |
| Hierarchy rows read from the database | validation checks every structural invariant and rebuild uses only the explicit adjacency, never plausible bounds | [structure validation tests](../../tests/Doka.EntityFrameworkCore.NestedSet.Specification/Integration/Validation/EnterpriseTests.Structure.cs) |

Each check accepts what is valid and rejects the rest; none is a list of
forbidden values. Raw SQL of the application and writes outside the library
are not input of the packages and are not checked.

## Hardening

| Mechanism | Where it is turned on |
| --- | --- |
| Nullable reference types, analyzers at `latest-Recommended` and warnings as errors | `Directory.Build.props` |
| Public API files, so that every change of the public API is visible | `src/Directory.Build.props` |
| No `unsafe` code in the packages | no project sets `AllowUnsafeBlocks` |
| Values as parameters and identifiers from the finalized model | [assurance case](security-design.md#sql-inputs-remain-data) |
| Registry locks and one transaction or savepoint per mutation | [assurance case](security-design.md#structural-mutations-are-atomic-and-serialized) |
| Rejection of unsupported providers, mappings and transaction states before structural work | [assurance case](security-design.md#failure-behavior-preserves-evidence) |
| Telemetry without identifiers, names, SQL or payload | [assurance case](security-design.md#diagnostics-do-not-export-application-data) |
| No input selects a .NET type; CA2326 and CA2327 as warnings | `.editorconfig`; the packages deserialize nothing |
| No XML, file paths, regular expressions, processes or outgoing calls from input; CA3075 and CA3077 as warnings | `.editorconfig`; the packages read no XML and open no file, process or network connection of their own |

The packages make no trimming or NativeAOT promise, so the trim and AOT
analyzers are not enabled.

## Static analysis and dependency review

| Check | Where it runs | What it blocks |
| --- | --- | --- |
| .NET analyzers at `latest-Recommended` with warnings as errors, and the public API files | every build, locally and in CI | a build with an analyzer warning or an undeclared public API change |
| Code style (`code-style.yml`) | `.github/workflows/ci.yml` | the required check `required / Required` |
| Architecture document (`architecture-document.yml`), which holds the package boundaries against the code | `.github/workflows/ci.yml` | the required check `required / Required` |
| CodeQL default setup for C# and GitHub Actions | GitHub code scanning on pull requests and weekly | a merge with an error or a high or critical security alert (ruleset `main`) |
| Workflow lint: actionlint, zizmor and shellcheck (`workflow-lint.yml`) | `.github/workflows/ci.yml` | the required check `required / Required` |
| Dependency review (`dependency-review.yml`) | `.github/workflows/dependency-review.yml` on pull requests | the required check `dependency-review / Review` for a new dependency with an advisory of high or critical severity or with a license outside the allowed set |
| NuGet audit of every project for direct and transitive advisories of every severity (`dependency-audit.yml`) | `.github/workflows/dependency-audit.yml`, every night | nothing in regular builds, which show an advisory as a warning; the audit run fails and shows the advisory |
| Locked restore of the committed `packages.lock.json` files | every CI build | a build whose resolved packages differ from the reviewed lock files |
| Dependabot updates for NuGet, the .NET SDK, GitHub Actions and the database images | `.github/dependabot.yml` | nothing; each update runs the CI |
| OpenSSF Scorecard | `.github/workflows/scorecard.yml`, every week | nothing; the results appear in code scanning |

The audit covers known NuGet advisories for the dependency graphs of the
projects. It does not find unknown vulnerabilities, and it does not cover the
installed SDK and runtime, the implementations of GitHub Actions or the
operating system of the database images; those follow the advisories of their
vendors and the Dependabot updates.

The dependency review allows the licenses Apache-2.0, BSD-2-Clause,
BSD-3-Clause, CC0-1.0, ISC, MIT, MIT-0, PostgreSQL and Unlicense, the defaults
of the shared workflow. Three packages have a reviewed license file instead of
such an expression and are allowed at exactly one version each: the SQL
Server driver packages `Microsoft.Data.SqlClient.SNI.runtime` 6.0.3 and
`Microsoft.Identity.Client.NativeInterop` 0.20.6, and `SQLite` 3.53.4. Any
other version of them fails the review until its license is reviewed. The
packages of this repository bundle none of their binaries.

For each finding of an audit:

1. Identify the exact package and version, the advisory and the direct or
   transitive dependency path in the report.
2. Distinguish a real advisory from unavailable data or an incomplete
   restore; a result counts as clean only when the advisory source was
   reachable.
3. Review a compatible update or a higher package floor. Do not silence the
   audit or add a blanket suppression.
4. Run the audit and the tests again. A passing audit alone is no evidence of
   compatibility.

A failed audit is visible in GitHub Actions; it opens no issue and no pull
request.

## Dynamic analysis evidence

The provider tests run against real servers of every database line in
containers and cover hostile identifiers, native key aliases, invalid
imports, rollback, cancellation, concurrent writers and late callback
changes. Property tests with FsCheck generate and shrink inputs for bounds,
complete tree identity, bulk geometry, sibling ordering and rejected imports.
The capacity tests run ten-million-node reads and million-node imports and
repairs against real databases. The
[test ownership](../support-and-qualification.md#test-ownership) lists the
projects. No fuzzing runs.

## Cryptographic boundary

The packages encrypt and decrypt nothing and handle no passwords or keys;
the driver of each provider owns TLS and authentication. The runtime uses
SHA-256 from the base class library to derive deterministic physical names
of registry tables, indexes and constraints, truncated to the identifier
limits of the database. These hashes are naming components; they protect no
secret. Signing of tags, packages and attestations happens in the release
workflows, not in the libraries.

## Reports, advisories, and credentials

- Vulnerabilities are reported privately as the
  [security policy](../../SECURITY.md) describes; private vulnerability
  reporting is enabled for the repository.
- A finding of the dependency audit is handled as the list under
  [Static analysis and dependency review](#static-analysis-and-dependency-review)
  describes.
- Secret scanning with push protection is enabled for the repository.
- The repository holds no credentials of a real system. The database
  services of `docker/compose.yml` use known test passwords and listen on
  the IPv4 loopback address only. The release obtains a short-lived nuget.org
  API key through Trusted Publishing in the publish job; the only stored
  secret is the nuget.org user name `NUGET_USER` of the `nuget` environment.
- If a real credential is exposed, it is revoked at its issuer first;
  deleting a line or rewriting history does not revoke a key. An incident
  that involves source, signing, nuget.org ownership or CI credentials stops
  publication until the affected authority is established again.

## Primary sources

- [GitHub: About code scanning with CodeQL](https://docs.github.com/en/code-security/code-scanning/introduction-to-code-scanning/about-code-scanning-with-codeql)
- [GitHub: About dependency review](https://docs.github.com/en/code-security/supply-chain-security/understanding-your-software-supply-chain/about-dependency-review)
- [NuGet: Auditing package dependencies](https://learn.microsoft.com/nuget/concepts/auditing-packages)
- [GitHub: About secret scanning](https://docs.github.com/en/code-security/secret-scanning/introduction/about-secret-scanning)
- [NuGet: Trusted Publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing)
- [FsCheck: Running tests](https://fscheck.github.io/FsCheck/RunningTests.html)

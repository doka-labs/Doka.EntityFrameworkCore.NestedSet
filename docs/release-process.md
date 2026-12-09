# Release process

## Release identity

A release is identified by its version, for example `10.4.1`, and by its
SSH-signed annotated tag, for example `v10.4.1`, on a commit of a release
line. It consists of the packages `Doka.NestedSet`,
`Doka.EntityFrameworkCore.NestedSet`,
`Doka.EntityFrameworkCore.NestedSet.MySql`,
`Doka.EntityFrameworkCore.NestedSet.Postgres`,
`Doka.EntityFrameworkCore.NestedSet.Sqlite` and
`Doka.EntityFrameworkCore.NestedSet.SqlServer`, which share one version, with
their symbol packages on nuget.org and the immutable GitHub release of the
tag, which holds the same packages, their SBOMs, the release notes and the
candidate manifest.

## Qualification stages

The stages run in this order:

1. **Preflight** (`release-preflight.yml` of `doka-labs/workflows`, called by
   `.github/workflows/release-candidate.yml`): checks that the run is on the
   head of a line that may publish the version, that `CHANGELOG.md` has its
   dated section and that tag and version are unused; resumes with the
   publication when a complete draft exists. Started by `workflow_dispatch`
   with the version.
2. **Qualification** (`.github/workflows/tests-unit.yml`, `tests-sqlite.yml`,
   `tests-mysql.yml`, `tests-postgres.yml`, `tests-sqlserver.yml` and
   `pack.yml` of the repository, `coverage-gate.yml` and
   `release-qualification.yml` of `doka-labs/workflows`): runs the core, unit,
   benchmark, sample, package consumer and SQLite tests and the tests of every
   database target with TRX results, measures the coverage of the run against
   `.github/coverage-policy.json`, packs the six packages with the version,
   then checks the TRX results of every test project, the toolchain of the
   line and the gates of `.github/release-policy.json`, here
   `required / Required` of the pull request that produced the commit and
   `coverage / Gate` of this run, binds the coverage evidence and attests the
   qualified commit. Started by the preflight.
3. **Candidate as draft release** (`release-candidate.yml` of
   `doka-labs/workflows`): checks identity and source binding of the
   packages, restores each in an isolated consumer, verifies the Portable
   PDBs, generates and validates an SBOM per package, attests provenance and
   SBOMs, and stores everything as a draft release. Started after the
   qualification.
4. **Check before the tag** (`Tag check` job of the same workflow): checks the
   changelog section, the unused tag and version again, and that the draft
   holds this run's candidate and passes the publish verification. Started
   after the SBOM attestations. Before the run, the maintainer has checked
   the release line with `./eng/pre-tag-check.sh`, which runs the same
   checks without the draft, plus the pull request qualification and the
   local signing setup.
5. **Tag**: the maintainer creates the SSH-signed annotated tag of the version
   on the candidate commit in the checkout of the line, verifies it with
   `git tag -v` and pushes only that tag.
6. **Approval**: a reviewer of the `nuget` environment approves the publish
   job, which then rechecks candidate, authority, environment, release
   workflow and the signed tag, and attests the admission.
7. **Publication** (`release-publish` action of `doka-labs/workflows`):
   pushes the packages and symbol packages to nuget.org with Trusted
   Publishing. Started by the approval.
8. **Readback** (same action): reads the packages back from nuget.org, signed
   and with their symbols, restores them in an isolated consumer, and then
   publishes the immutable GitHub release; afterwards `api-reference.yml` of
   `doka-labs/workflows` publishes the API reference site. Started after the
   publication.

## Attestation

| Subject | Attestation | Created by |
| --- | --- | --- |
| Qualified commit | release qualification, release line snapshot | `release-qualification.yml` |
| Each `.nupkg` and `.snupkg`, and `candidate.json` | build provenance (`https://slsa.dev/provenance/v1`) | `release-candidate.yml` |
| Each `.nupkg` | SBOM (`https://spdx.dev/Document/v2.2`) | `release-candidate.yml` |
| `candidate.json` | release admission | the publish job of `.github/workflows/release-candidate.yml` |

## Publication boundary

Everything up to the draft release is private to the repository and can be
deleted. The pushed tag is the first public and permanent step: the version
cannot be reused. The push to nuget.org is irreversible; before it stands the
approval in the `nuget` environment, and the publish job checks everything
again right before the first push.

## Recovery

- A failed preflight, test, qualification or candidate leaves at most a draft
  release; see
  [Candidate failed or draft incomplete](operations/release-publication.md#candidate-failed-or-draft-incomplete).
- A publish job that ends with the readback pending leaves the packages on
  nuget.org and the release a draft; see
  [Publication waits for the nuget.org readback](operations/release-publication.md#publication-waits-for-the-nugetorg-readback).
- A pushed tag whose publication cannot complete leaves the version taken;
  see [Tag pushed, publication not possible](operations/release-publication.md#tag-pushed-publication-not-possible).
- A published version with a defect stays on nuget.org; see
  [Faulty version on nuget.org](operations/release-publication.md#faulty-version-on-nugetorg).

## Evidence limits

- The attestations prove which workflow built which bytes from which commit,
  not that the code is free of defects.
- The tests prove the behavior of the platform matrix, not of other server
  versions, forks or operating systems.
- The SBOM lists the packages that the isolated consumer restored, not
  dependencies an application adds.
- The release admission proves the approval in the environment, not a review
  of the code by a second person.
- None of the evidence proves an application's authorization, schema
  customizations, backups or the capacity of its workload.

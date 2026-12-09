# Release lines

## Current configuration

[Support and qualification](../support-and-qualification.md#framework-release-lines)
lists the lines, and `.github/release-policy.json` on `main` is their source.

## Normal release

A release of an active line follows
[Release publication](release-publication.md), started on the branch of the
line; the release policy on `main` decides whether the line may publish the
version.

## Prepare and activate a line

[D-021](../decisions/D-021-release-lines-and-monotonic-publication.md)
records the rules: the branch name of a line is exact, so the `x` in
`maintenance/10.x` is literal, and at most one active line owns a package
major. The policy already declares `maintenance/10.x` as `inactive`; the copy
of the policy on that branch keeps it so, because only the policy on `main`
decides about publication. Line 10 moves to `maintenance/10.x` when `main`
moves to package major 11:

1. Create the branch of the line from the commit of the last release it
   maintains, here `v10.4.1`; skip this step when the branch exists. The
   ruleset `main` already protects the branch name:

   ```sh
   git push origin "$(git rev-parse 'v10.4.1^{commit}')":refs/heads/maintenance/10.x
   ```

   Expected: `* [new branch]` followed by `maintenance/10.x`.

2. In the pull request into `main` that moves `main` to package major 11, set
   `packageMajor` of the `main` line to `11` and the line
   `maintenance/10.x` in `lines` of `.github/release-policy.json` to state
   `prepared`:

   ```json
   {
     "sourceRef": "refs/heads/maintenance/10.x",
     "role": "maintenance",
     "packageMajor": 10,
     "channel": "stable-and-prerelease",
     "upstreamStage": "ga",
     "state": "prepared"
   }
   ```

   Raise `revision`. `.github/dependabot.yml` must list every active line;
   while it differs, the job `policy / Check` of the pull request fails and
   its job summary shows the expected file under
   `Expected .github/dependabot.yml`. Copy that file into
   `.github/dependabot.yml` and push it to the pull request.

3. Qualify the line without publishing:

   ```sh
   gh workflow run release-candidate.yml --repo doka-labs/Doka.EntityFrameworkCore.NestedSet --ref maintenance/10.x -f version=10.4.2 -f qualification-only=true
   ```

   Expected: no output; the run on `maintenance/10.x` ends with every job
   successful and publishes nothing.

4. In a second pull request into `main`, set the state of the line to
   `active`.

5. Directly after that merge, admit the branch in the deployment branches of
   the environment `nuget`, because a publication checks that the environment
   grants exactly the branches of the active lines:

   ```sh
   gh api -X POST repos/doka-labs/Doka.EntityFrameworkCore.NestedSet/environments/nuget/deployment-branch-policies -f name=maintenance/10.x -f type=branch --jq '{name, type}'
   ```

   Expected: `{"name":"maintenance/10.x","type":"branch"}`.

A prepared line can be qualified, only an active line can publish. To end a
line, set its state to `inactive` in the same way and remove its branch from
the environment `nuget`.

## Stable status and Latest

GitHub marks a release Latest only when it is a stable version strictly newer
than the current Latest; a pre-release or a maintenance release of a lower
version never becomes Latest. So Latest always shows the newest stable
version, also when an older line publishes later. A 10.x maintenance release
remains stable after a stable 11.x exists, but it does not become Latest.

## Failure and recovery

### Line rejected by the release policy

**Detect.** `release-policy-check.yml` or the preflight fails with a message
about the line.

**Collect evidence.** The message of the failed job and the policy on `main`:

```sh
gh api repos/doka-labs/Doka.EntityFrameworkCore.NestedSet/contents/.github/release-policy.json --jq .content | base64 --decode
```

Expected: the policy as JSON; the line of the failed run is listed with its
`sourceRef`, `packageMajor` and `state`.

**Act.**

1. Correct the entry of the line or the `VersionPrefix` of its branch in a
   pull request.
2. Start the failed run again.

**Verify.** The policy check passes for the line.

## Ongoing qualification and dependency servicing

Dependabot opens version updates per active line from
`.github/dependabot.yml`; each update runs the CI of its line. Its security
updates go to the default branch only, so the audit of every other line is
what reports a vulnerable dependency there. `dependency-audit.yml` audits
`main` every night, and `maintenance.yml` runs the tests of every database
target once a week on `main`. `release-lines.yml` dispatches both workloads
on every other active line at its protected head and verifies each run.

`.github/dependabot-template.yml` holds the entries that
`.github/dependabot.yml` repeats for every active line:

- NuGet packages, GitHub Actions and the .NET SDK are proposed weekly, each
  with at most one open pull request, three days after a version appeared.
  The NuGet packages and the actions each share one group.
- The release policy keeps `Doka.EntityFrameworkCore.MySql`, the
  SafeMigrations packages, `Npgsql.EntityFrameworkCore.PostgreSQL`,
  `System.Security.Cryptography.Pkcs` and `dotnet-ef` at the major of their
  line and the EF Core packages at the framework of their line, so two lines
  are serviced independently.
- Database images are proposed monthly as one group: MySQL and MariaDB only
  as patches within their line, PostgreSQL within its major. A new server
  line is a support decision.

When the support of a line ends, complete an affected publication first, then
set the line to `inactive`; its schedules and Dependabot entries end with the
state. Tags, releases and their evidence stay.

## Primary sources

- [GitHub: Get the latest release](https://docs.github.com/en/rest/releases/releases#get-the-latest-release)
- [GitHub: About rulesets](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-rulesets/about-rulesets)

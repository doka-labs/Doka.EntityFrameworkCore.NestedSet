# Versioning

## Public API

The public API of Doka.EntityFrameworkCore.NestedSet is:

- every element listed in `PublicAPI.Shipped.txt` of the six projects under
  `src/`, with the behavior its XML documentation describes;
- the failure codes of `NestedSetErrorCode` and the validation codes of
  `NestedSetValidationCode`;
- the EF Core event `Doka.EntityFrameworkCore.NestedSet.Query.AncestorIndexWithoutReader`
  with the `EventId` 70004;
- the names of the activity source and the meter, their activities,
  instruments and tags, as [Diagnostics and observability](docs/diagnostics.md)
  lists them;
- the stored hierarchy format: the structural roles, the generated tree
  registry and the generated structural indexes, as
  [Migrations and indexes](docs/guides/migrations.md) describes them.

Not part of the public API are `internal` types, also those that an adapter
package of this repository uses through `InternalsVisibleTo`, the exact text
of generated SQL, and the texts of exception, validation and log messages. An
application that reacts to a failure checks `NestedSetException.Code` or the
validation code, not a message.

## Semantic versioning

Versions follow [Semantic Versioning 2.0.0](https://semver.org/spec/v2.0.0.html):

- a major version changes the public API incompatibly, or moves to the next
  major version of .NET and EF Core;
- a minor version adds to the public API compatibly or deprecates an element;
- a patch version fixes behavior that contradicts the documentation, without
  changing the public API.

## Pre-releases

A pre-release carries the suffix `-rc.N`, for example `11.0.0-rc.1`. A
pre-release is not stable: its public API and behavior can change until the
stable version of the same number.

## Breaking changes

Each of these is a breaking change and needs a new major version:

- **Source:** code that compiled no longer compiles, for example a removed
  overload.
- **Binary:** an application built against the earlier version no longer runs
  without a rebuild, for example a changed return type.
- **Behavior:** the same call gives another result, for example another
  sibling order for the same tree and ordering configuration.

Single changes are classified by the
[.NET rules for library changes](https://learn.microsoft.com/dotnet/core/compatibility/library-change-rules).

Two earlier minor versions contained a breaking change as a recorded
exception: 10.1.0 replaced the options-level registration with the adapter
packages ([D-020](docs/decisions/D-020-provider-owned-runtime-packages.md)),
and 10.3.0 made the `CancellationToken` of owned asynchronous operations a
required argument. The [upgrade guide](docs/guides/upgrading.md) describes
both changes.

## Deprecation

An element is deprecated in a minor version with `ObsoleteAttribute` and a
message that names its replacement, listed under `Deprecated` in the
changelog, and removed no earlier than the next major version.

## Public API change detection

`Microsoft.CodeAnalysis.PublicApiAnalyzers` compares every build with
`PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`; a public element missing
from them fails the build, so every change of the public API is visible in a
pull request. Package validation (`EnablePackageValidation`) runs at pack
time and compares each package with the last stable version on nuget.org that
`PackageValidationBaselineVersion` in `src/Directory.Build.props` names.

## Package versions

The six packages are released together with the same version. Their major
version is the major version of .NET and EF Core they target: `10.x` targets
.NET 10 and EF Core 10. Each adapter package depends on exactly the
`Doka.EntityFrameworkCore.NestedSet` package of the same release, for example
`[10.4.1]`, because it uses internal members of that package; an application
updates all NestedSet packages together. `Doka.EntityFrameworkCore.NestedSet`
depends on `Doka.NestedSet` from the same version on.

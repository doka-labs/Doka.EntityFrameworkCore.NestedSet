# Documentation

Doka.EntityFrameworkCore.NestedSet stores ordered nested-set hierarchies in
ordinary Entity Framework Core entities on MySQL, MariaDB, PostgreSQL, SQLite
and SQL Server. These documents show how to map, query, change, migrate and
operate such hierarchies, what the packages support, how they are released and
secured, and why they are built the way they are; the
[API reference](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/)
describes every public type and member.

## Tutorials

| Document | Purpose |
| --- | --- |
| [Getting started](getting-started.md) | Build a first Doka MySQL or MariaDB application with a hierarchy, from the entity to the migration. |

## How-to guides

| Document | Purpose |
| --- | --- |
| [Upgrade between versions](guides/upgrading.md) | Review what an application must change when it moves to a newer version. |
| [Queries and mutations](guides/queries-and-mutations.md) | Query trees and insert, move, delete, validate and rebuild nodes through the facade. |
| [Query composition](guides/query-composition.md) | Project several subtrees or ancestor paths in one deferred EF Core query. |
| [Bulk import](guides/bulk-import.md) | Import complete forests and subtrees atomically. |
| [Migrations and indexes](guides/migrations.md) | Create and review the EF Core migrations of a hierarchy, its indexes and the tree registry. |
| [Deployment and recovery](runbooks/deployment-and-recovery.md) | Prepare a deployment and recover from failures during operation. |
| [Troubleshooting](troubleshooting.md) | Find the cause and fix of a failure in configuration, environment or operation. |
| [Release lines](operations/release-lines.md) | Prepare, activate and service a release line. |
| [Release publication](operations/release-publication.md) | Publish a version and recover from a failed publication. |
| [Verify a release](security/release-verification.md) | Check the signature, provenance and packages of a published release. |

## Reference

| Document | Purpose |
| --- | --- |
| [Configuration](configuration.md) | The mapping of the structural roles, the context integration and the optional schema features. |
| [Sibling ordering](ordering.md) | Automatic and manual sibling order and their behavior on insert, move and save. |
| [Diagnostics and observability](diagnostics.md) | Typed failures, activities, metrics and their tags. |
| [Support and qualification](support-and-qualification.md) | Supported platforms, release lines, maintenance and what the tests cover. |
| [Limitations](limitations.md) | What the packages do not support and what stays with the application. |
| [Repository settings](operations/repository-settings.md) | Settings of the repository, its environments, GitHub Pages and nuget.org. |
| [OpenSSF Best Practices evidence](openssf-best-practices.md) | Where each OpenSSF criterion is met. |

## Explanation

| Document | Purpose |
| --- | --- |
| [Architecture](architecture.md) | How the packages, the adapters and the tests fit together. |
| [Hierarchy model](hierarchy-model.md) | What Scope, TreeId, parent, bounds, depth and position mean. |
| [Transactions and locking](transactions-and-locking.md) | How mutations own transactions, savepoints and tree locks. |
| [Performance and capacity](performance.md) | The cost model of reads and writes and the capacity the tests exercise. |
| [Release governance](release-governance.md) | The rules a release follows. |
| [Release process](release-process.md) | The stages and guarantees of a release. |
| [Security design](security/security-design.md) | Threats, controls, assurance cases and deployment requirements. |
| [Secure development](security/secure-development.md) | The security checks of development. |
| [Decisions](decisions/README.md) | The architecture decisions and their history. |

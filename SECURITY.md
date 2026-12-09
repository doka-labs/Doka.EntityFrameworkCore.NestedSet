# Security policy

Reporting channels, response targets, and disclosure follow the [Doka Labs security policy](https://github.com/doka-labs/.github/blob/main/SECURITY.md). This file adds what applies to Doka.EntityFrameworkCore.NestedSet only.

## System and scope

The policy covers the six shipped packages: `Doka.NestedSet`, the
database-independent node and bounds contracts;
`Doka.EntityFrameworkCore.NestedSet`, which maintains ordered nested-set
forests through the application's `DbContext`; and its adapters
`Doka.EntityFrameworkCore.NestedSet.MySql`,
`Doka.EntityFrameworkCore.NestedSet.Postgres`,
`Doka.EntityFrameworkCore.NestedSet.Sqlite` and
`Doka.EntityFrameworkCore.NestedSet.SqlServer`. They are libraries inside the
process of an application, not a hosted service. The application selects the
database, its credentials, its transactions and which caller may use which
Scope and TreeId. NestedSet is not an authentication or authorization
service, a secret store or a distributed transaction coordinator.

## Threat model and trust boundaries

- [Application to NestedSet API](docs/security/security-design.md#application-to-nestedset-api)
- [NestedSet to EF Core, provider and database](docs/security/security-design.md#nestedset-to-ef-core-provider-and-database)
- [Other writers to the hierarchy tables](docs/security/security-design.md#other-writers-to-the-hierarchy-tables)
- [NestedSet to telemetry exporters](docs/security/security-design.md#nestedset-to-telemetry-exporters)
- [Repository to build and release workflows](docs/security/security-design.md#repository-to-build-and-release-workflows)

## Security invariants

1. A documented query or mutation stays inside its complete Scope and TreeId;
   keys or bounds of another Scope or tree never resolve an anchor, parent,
   ancestor, descendant, subtree or tree
   ([assurance case](docs/security/security-design.md#scope-and-treeid-isolation-is-structural)).
2. A completed mutation leaves parent, bounds, depth and position consistent,
   and library writers of the same tree serialize through its registry lock
   inside one transaction or savepoint
   ([assurance case](docs/security/security-design.md#structural-mutations-are-atomic-and-serialized)).
3. Runtime Scope, key, ordering and payload values stay parameters, and
   physical identifiers come from the finalized EF model
   ([assurance case](docs/security/security-design.md#sql-inputs-remain-data)).
4. Unsupported providers, mappings, transaction states and retry boundaries
   fail before structural work, and cleanup preserves the original failure
   ([assurance case](docs/security/security-design.md#failure-behavior-preserves-evidence)).
5. Library metrics and activities carry only bounded classifications and no
   keys, Scope or TreeId values, entity or table names, SQL, messages or
   payload
   ([assurance case](docs/security/security-design.md#diagnostics-do-not-export-application-data)).
6. A deleted TreeId stays reserved until an explicit administrative purge
   ([assurance case](docs/security/security-design.md#treeid-reuse-is-an-explicit-administrative-action)).
7. Release identity, the authorized signature, provenance, the qualified
   package content and the readback from nuget.org agree before a release is
   accepted
   ([assurance case](docs/security/security-design.md#release-evidence-belongs-to-the-released-bytes)).

## Reportable findings and severity context

Severity uses the qualitative scale of the
[CVSS specification](https://www.first.org/cvss/specification-document).

| Finding | Severity | Reason |
| --- | --- | --- |
| A release channel compromise that can replace packages or attestations | Critical | every application that updates would receive the replacement |
| A cross-Scope or cross-tree read, write, traversal or repair through the documented API | High | data of another tenant or tree is disclosed or changed |
| An API path that acts on another Scope, TreeId or operation than the one the caller requested, so the authorization of the application does not cover it | High | the application authorized a different change than the one made |
| SQL injection or identifier confusion through NestedSet | High | schema and data of the database account can be read or changed |
| Structural corruption through a documented operation, a concurrent library writer or a supported transaction path | High | the hierarchy loses integrity without an error |
| A lock, retry, cancellation, savepoint or rollback path that duplicates or partially applies a mutation | High | the database and the caller disagree about what happened |
| A TreeId that becomes reusable without an explicit purge | Medium | a new tree can inherit references meant for a deleted one |
| Library telemetry that exposes keys, Scope or TreeId values, SQL or payload | Medium | recipients of telemetry gain access to application identifiers |
| Unbounded work beyond the documented resource boundary from a request the application considers small | Medium | availability of the application and the database |
| A hardening gap limited to local tooling, test fixtures or unusual configuration | Low | no effect under the default configuration |

## Exclusions and ownership

| Not a vulnerability of this repository | Owner |
| --- | --- |
| Authentication and the authorization of Scope, TreeId, operation and maintenance calls | the application |
| Raw SQL, triggers, scripts and other ORMs that write hierarchy columns outside the library | the application |
| Role, privilege and other domain semantics built on top of a hierarchy | the application |
| Database accounts, transport security, network policy and backups | the operator |
| Protection of telemetry backends, audit stores and incident evidence | the operator |
| Vulnerabilities in `Microsoft.EntityFrameworkCore.*` | Microsoft, through the [MSRC Researcher Portal](https://msrc.microsoft.com/report) |
| Vulnerabilities in `Doka.EntityFrameworkCore.MySql` | the [Doka.EntityFrameworkCore.MySql project](https://github.com/doka-labs/Doka.EntityFrameworkCore.MySql/security/advisories) |
| Vulnerabilities in `Npgsql.EntityFrameworkCore.PostgreSQL` | the [Npgsql project](https://github.com/npgsql/efcore.pg/security/advisories) |
| Vulnerabilities in `Microsoft.Data.SqlClient` and `System.Security.Cryptography.Pkcs`, which the SQL Server adapter brings | Microsoft, through the [MSRC Researcher Portal](https://msrc.microsoft.com/report) |
| Vulnerabilities in `SQLitePCLRaw`, which `Microsoft.EntityFrameworkCore.Sqlite` brings | the [SQLitePCL.raw project](https://github.com/ericsink/SQLitePCL.raw/security) |
| Vulnerabilities in `MySqlConnector`, which `Doka.EntityFrameworkCore.MySql` brings | the [MySqlConnector project](https://github.com/mysql-net/MySqlConnector/security) |
| Vulnerabilities in the optional `Doka.EntityFrameworkCore.SafeMigrations` packages | the [Doka.EntityFrameworkCore.SafeMigrations project](https://github.com/doka-labs/Doka.EntityFrameworkCore.SafeMigrations/security/advisories) |
| Vulnerabilities in the shared workflows and tools of `doka-labs/workflows` | the [doka-labs/workflows project](https://github.com/doka-labs/workflows/security/advisories) |
| Vulnerabilities in GitHub Actions, its hosted runners or GitHub releases | GitHub, through its [bug bounty program](https://bounty.github.com/) |
| Vulnerabilities in nuget.org or its Trusted Publishing | Microsoft, through the [MSRC Researcher Portal](https://msrc.microsoft.com/report) |
| Vulnerabilities in a database server | the vendor of the server |

A defect of a dependency can still expose a defect of the integration in
NestedSet; the actual boundary decides who owns a report.

## Limitations and compensating controls

- Every writer that changes Scope, TreeId, parent, bounds, depth or position
  must use the library; validation and rebuild from the explicit adjacency
  detect and repair damage from a writer that bypassed it.
- SQLite serializes all writers of a database; independent TreeIds give no
  independent write lanes there.
- A connection failure during commit can leave the outcome unknown; the
  application reconciles from a new context instead of retrying blindly.
- Large trees, deep imports, validation and rebuild consume resources in
  proportion to their data; the application limits request sizes, sets
  timeouts and authorizes maintenance operations.
- Library telemetry is operational instrumentation, not an audit trail; the
  application records authorized business actions itself.
- A single maintainer releases; the signed tag, the environment approval and
  the attestations make every step verifiable afterwards.

## Supported versions

Which versions receive security fixes is stated in
[Support and qualification](docs/support-and-qualification.md#maintenance).

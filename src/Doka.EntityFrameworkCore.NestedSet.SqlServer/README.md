# Doka.EntityFrameworkCore.NestedSet.SqlServer

This package runs the nested-set hierarchies of [Doka.EntityFrameworkCore.NestedSet](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet) on SQL Server. It is for applications that use the `Microsoft.EntityFrameworkCore.SqlServer` EF Core provider and store trees such as folders, organizational units or user groups in ordinary entities.

## Features

- Register with one call, `sqlServer.UseNestedSets()`, inside the `UseSqlServer(...)` callback.
- Read whole trees, subtrees and ancestor paths with indexed range queries.
- Move, insert and delete nodes atomically while the registry row of each affected tree serializes concurrent writers.
- Run composed hierarchy queries with plan hints that keep SQL Server from reusing a plan compiled for the first selection.
- Generate the structural indexes and the tree registry with ordinary EF Core migrations.

## Compatibility

| Package | .NET | EF Core | Microsoft.EntityFrameworkCore.SqlServer | Databases |
| --- | --- | --- | --- | --- |
| `11.x` | 11 (`net11.0`) | 11.0, from 11.0.1 | `[11.0.1,12.0.0)` | SQL Server 2019, 2022 and 2025 |
| `10.x` | 10 (`net10.0`) | 10.0, from 10.0.16 | `[10.0.16,11.0.0)` | SQL Server 2019, 2022 and 2025 |

EF Core 11 assumes compatibility level 160 (SQL Server 2022). An 11.x application on SQL Server 2019 selects level 150 with `UseSqlServer(..., o => o.UseCompatibilityLevel(150))`.

`System.Security.Cryptography.Pkcs` is required from 11.0.1 in 11.x and from 10.0.16 in 10.x. A caller transaction must use `SET XACT_ABORT OFF` and a connection without Multiple Active Result Sets, because hierarchy writes use savepoints.

## Installation

Prerequisites:

- A project that targets `net11.0` (`net10.0` for a 10.x version) and configures its `DbContext` with `UseSqlServer(...)`.
- A SQL Server instance in the version of the Compatibility table, with `MultipleActiveResultSets` off in the connection string.
- [Doka.EntityFrameworkCore.NestedSet](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet) and [Doka.NestedSet](https://www.nuget.org/packages/Doka.NestedSet) are installed transitively; the adapter requires exactly the common package of its own version, so keep all NestedSet packages of an application on the same version.

```bash
dotnet add package Doka.EntityFrameworkCore.NestedSet.SqlServer
```

The project file then contains a `PackageReference` to `Doka.EntityFrameworkCore.NestedSet.SqlServer`, and the restore adds the common packages and `Microsoft.EntityFrameworkCore.SqlServer`.

## Getting started

The example registers the adapter, maps a folder hierarchy and creates a tree with one child.

```csharp
using Doka.EntityFrameworkCore.NestedSet;
using Microsoft.EntityFrameworkCore;

services.AddDbContext<ApplicationDbContext>(options => options
    .UseSqlServer(connectionString, sqlServer => sqlServer.UseNestedSets()));

var folders = context.NestedSet<Folder>();
var root = new Folder { Name = "Root" };
await folders.InsertRootAsync(root, Guid.NewGuid(), cancellationToken);
await folders.InsertChildAsync(new Folder { Name = "Documents" }, root.Id, cancellationToken);

public sealed class FolderConfiguration : IEntityTypeConfiguration<Folder>
{
    public void Configure(EntityTypeBuilder<Folder> builder)
    {
        builder.HasKey(folder => folder.Id);
        builder.HasNestedSet(nestedSet => nestedSet
            .HasNodeKey(folder => folder.Id)
            .HasTreeId(folder => folder.TreeId)
            .HasParent(folder => folder.ParentId)
            .HasBounds(folder => folder.Left, folder => folder.Right)
            .HasDepth(folder => folder.Depth)
            .HasPosition(folder => folder.Position)
            .OrderBy(folder => folder.Name));
    }
}
```

## Examples

### Read a subtree with a payload filter

The anchor is resolved in the same SQL statement; the query stays composable and is not tracked.

```csharp
var documents = await context.NestedSet<Folder>()
    .DescendantsOf(rootId)
    .Where(folder => folder.Name.StartsWith("D"))
    .ToListAsync(cancellationToken);
```

### Move a subtree and validate the tree

The move runs in one transaction under the tree lock; validation reads the stored structure afterwards.

```csharp
var folders = context.NestedSet<Folder>();
await folders.MoveToAsync(folderId, newParentId, cancellationToken);

var report = await folders.InTree(treeId)
    .ValidateAsync(NestedSetValidationLevel.Full, cancellationToken);
```

## Related packages

| Package | Purpose |
| --- | --- |
| [Doka.NestedSet](https://www.nuget.org/packages/Doka.NestedSet) | EF-independent node contracts, validated bounds and in-memory ancestry predicates. |
| [Doka.EntityFrameworkCore.NestedSet](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet) | The common EF Core engine: mapping, queries, query composition, mutations, ordering, transactions, validation and rebuild; installed transitively by every adapter. |
| [Doka.EntityFrameworkCore.NestedSet.MySql](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.MySql) | Runs the hierarchy on MySQL and MariaDB through `Doka.EntityFrameworkCore.MySql`. |
| [Doka.EntityFrameworkCore.NestedSet.Postgres](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.Postgres) | Runs the hierarchy on PostgreSQL through `Npgsql.EntityFrameworkCore.PostgreSQL`. |
| [Doka.EntityFrameworkCore.NestedSet.Sqlite](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.Sqlite) | Runs the hierarchy on SQLite through `Microsoft.EntityFrameworkCore.Sqlite`. |

## Documentation

- [Repository README](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/README.md): the complete description of the data model, registration, queries, mutations, ordering and transactions.
- [Performance and capacity](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/docs/performance.md#sql-server-composition-plans): the plan hints of composed queries.
- [Transactions and locking](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/docs/transactions-and-locking.md#transaction-ownership): the savepoint requirements of caller transactions.
- [API reference](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/): every public type and member.

## Feedback and support

- [Issues](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/issues): defects, feature requests and usage questions.
- [SUPPORT.md](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/SUPPORT.md): the channel for each kind of request and what an actionable report contains.

## License

This package is licensed under the MIT License (SPDX identifier `MIT`); see [LICENSE](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/LICENSE).

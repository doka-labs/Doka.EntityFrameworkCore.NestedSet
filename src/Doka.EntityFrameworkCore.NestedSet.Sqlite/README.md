# Doka.EntityFrameworkCore.NestedSet.Sqlite

This package runs the nested-set hierarchies of [Doka.EntityFrameworkCore.NestedSet](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet) on SQLite. It is for applications, tools and tests that use the `Microsoft.EntityFrameworkCore.Sqlite` EF Core provider and store trees in a file or in memory.

## Features

- Register with one call, `sqlite.UseNestedSets()`, inside the `UseSqlite(...)` callback.
- Read whole trees, subtrees and ancestor paths with indexed range queries.
- Move, insert and delete nodes atomically inside SQLite's single-writer transactions.
- Generate the structural indexes and the tree registry with ordinary EF Core migrations.

## Compatibility

| Package | .NET | EF Core | Microsoft.EntityFrameworkCore.Sqlite | Databases |
| --- | --- | --- | --- | --- |
| `11.x` | 11 (`net11.0`) | 11.0, from 11.0.1 | `[11.0.1,12.0.0)` | the default native bundle of `Microsoft.EntityFrameworkCore.Sqlite` |
| `10.x` | 10 (`net10.0`) | 10.0, from 10.0.16 | `[10.0.16,11.0.0)` | the default native bundle of `Microsoft.EntityFrameworkCore.Sqlite` |

SQLite serializes all writers of a database; independent trees give no independent write lanes.

## Installation

Prerequisites:

- A project that targets `net11.0` (`net10.0` for a 10.x version) and configures its `DbContext` with `UseSqlite(...)`.
- [Doka.EntityFrameworkCore.NestedSet](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet) and [Doka.NestedSet](https://www.nuget.org/packages/Doka.NestedSet) are installed transitively; the adapter requires exactly the common package of its own version, so keep all NestedSet packages of an application on the same version.

```bash
dotnet add package Doka.EntityFrameworkCore.NestedSet.Sqlite
```

The project file then contains a `PackageReference` to `Doka.EntityFrameworkCore.NestedSet.Sqlite`, and the restore adds the common packages and `Microsoft.EntityFrameworkCore.Sqlite`.

## Getting started

The example registers the adapter, maps a folder hierarchy and creates a tree with one child.

```csharp
using Doka.EntityFrameworkCore.NestedSet;
using Microsoft.EntityFrameworkCore;

services.AddDbContext<ApplicationDbContext>(options => options
    .UseSqlite(connectionString, sqlite => sqlite.UseNestedSets()));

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
| [Doka.EntityFrameworkCore.NestedSet.SqlServer](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.SqlServer) | Runs the hierarchy on SQL Server through `Microsoft.EntityFrameworkCore.SqlServer`. |

## Documentation

- [Repository README](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/README.md): the complete description of the data model, registration, queries, mutations, ordering and transactions.
- [Transactions and locking](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/docs/transactions-and-locking.md#provider-lock-behavior): how SQLite serializes writers.
- [API reference](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/): every public type and member.

## Feedback and support

- [Issues](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/issues): defects, feature requests and usage questions.
- [SUPPORT.md](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/SUPPORT.md): the channel for each kind of request and what an actionable report contains.

## License

This package is licensed under the MIT License (SPDX identifier `MIT`); see [LICENSE](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/LICENSE).

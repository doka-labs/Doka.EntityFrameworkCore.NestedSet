# Doka.EntityFrameworkCore.NestedSet.Postgres

This package runs the nested-set hierarchies of [Doka.EntityFrameworkCore.NestedSet](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet) on PostgreSQL. It is for applications that use the `Npgsql.EntityFrameworkCore.PostgreSQL` EF Core provider and store trees such as folders, organizational units or user groups in ordinary entities.

## Features

- Register with one call, `postgres.UseNestedSets()`, inside the `UseNpgsql(...)` callback.
- Read whole trees, subtrees and ancestor paths with indexed range queries.
- Move, insert and delete nodes atomically while the registry row of each affected tree serializes concurrent writers.
- Generate the structural indexes with PostgreSQL partial-index predicates and the tree registry through ordinary EF Core migrations.

## Compatibility

| Package | .NET | EF Core | Npgsql.EntityFrameworkCore.PostgreSQL | Databases |
| --- | --- | --- | --- | --- |
| `11.x` | 11 (`net11.0`) | 11.0, from 11.0.1 | `[11.0.0,12.0.0)` | PostgreSQL 15, 16, 17, 18 and 19 |
| `10.x` | 10 (`net10.0`) | 10.0, from 10.0.16 | `[10.0.4,11.0.0)` | PostgreSQL 15, 16, 17, 18 and 19 |

Npgsql 11 assumes PostgreSQL 16 by default. An 11.x application on PostgreSQL 15 selects its version with `UseNpgsql(..., o => o.SetPostgresVersion(15, 0))`.

## Installation

Prerequisites:

- A project that targets `net11.0` (`net10.0` for a 10.x version) and configures its `DbContext` with `UseNpgsql(...)`.
- A PostgreSQL server in one of the versions of the Compatibility table.
- [Doka.EntityFrameworkCore.NestedSet](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet) and [Doka.NestedSet](https://www.nuget.org/packages/Doka.NestedSet) are installed transitively; the adapter requires exactly the common package of its own version, so keep all NestedSet packages of an application on the same version.

```bash
dotnet add package Doka.EntityFrameworkCore.NestedSet.Postgres
```

The project file then contains a `PackageReference` to `Doka.EntityFrameworkCore.NestedSet.Postgres`, and the restore adds the common packages and `Npgsql.EntityFrameworkCore.PostgreSQL`.

## Getting started

The example registers the adapter, maps a folder hierarchy and creates a tree with one child.

```csharp
using Doka.EntityFrameworkCore.NestedSet;
using Microsoft.EntityFrameworkCore;

services.AddDbContext<ApplicationDbContext>(options => options
    .UseNpgsql(connectionString, postgres => postgres.UseNestedSets()));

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
| [Doka.EntityFrameworkCore.NestedSet.Sqlite](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.Sqlite) | Runs the hierarchy on SQLite through `Microsoft.EntityFrameworkCore.Sqlite`. |
| [Doka.EntityFrameworkCore.NestedSet.SqlServer](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.SqlServer) | Runs the hierarchy on SQL Server through `Microsoft.EntityFrameworkCore.SqlServer`. |

## Documentation

- [Repository README](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/README.md): the complete description of the data model, registration, queries, mutations, ordering and transactions.
- [Migrations and indexes](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/docs/guides/migrations.md#postgresql-index-predicates): the partial-index predicates of the structural indexes.
- [API reference](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/): every public type and member.

## Feedback and support

- [Issues](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/issues): defects, feature requests and usage questions.
- [SUPPORT.md](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/SUPPORT.md): the channel for each kind of request and what an actionable report contains.

## License

This package is licensed under the MIT License (SPDX identifier `MIT`); see [LICENSE](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/LICENSE).

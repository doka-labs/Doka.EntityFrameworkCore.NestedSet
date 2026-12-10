# Doka.EntityFrameworkCore.NestedSet

This package adds persistent, ordered nested-set hierarchies to ordinary Entity Framework Core entities, with explicit tree identity, optional Scope isolation, composable queries and atomic structural changes. It is the common engine of the adapter packages and has no database provider of its own: an application installs the adapter of its database, which brings this package and [Doka.NestedSet](https://www.nuget.org/packages/Doka.NestedSet) transitively.

## Features

- Map the structural roles of an existing entity with `HasNestedSet(...)` in its `IEntityTypeConfiguration<TEntity>`.
- Keep several independent trees per table, each with a stable `TreeId` and its own coordinates, optionally partitioned by a Scope.
- Query trees, subtrees, children, descendants, ancestors and parents as composable, no-tracking EF Core queries.
- Project several subtrees or ancestor paths in one deferred query with `SelectSubtrees`, `SelectAncestors` and the path filters.
- Insert, move, detach, delete and bulk import nodes atomically in a library transaction or a savepoint of the caller's transaction.
- Keep siblings in a configured order, also when a coordinated `SaveChanges` changes a sort field or a parent.
- Validate a tree and rebuild bounds, depth and position from the adjacency.

## Compatibility

| Package | .NET | EF Core |
| --- | --- | --- |
| `11.x` | 11 (`net11.0`) | 11.0, from 11.0.1 |
| `10.x` | 10 (`net10.0`) | 10.0, from 10.0.16 |

The databases come with the adapters: MySQL 8.4 and 9.7, MariaDB 10.11, 11.4, 11.8 and 12.3, PostgreSQL 15 to 19, SQLite and SQL Server 2019, 2022 and 2025.

`Doka.EntityFrameworkCore.NestedSet` does not support `PublishTrimmed` or `PublishAot`.

## Installation

Prerequisites:

- A project that targets `net11.0` (`net10.0` for a 10.x version) with an EF Core `DbContext`.
- One adapter package for the database: `Doka.EntityFrameworkCore.NestedSet.MySql`, `.Postgres`, `.Sqlite` or `.SqlServer`. Each adapter requires exactly the version of this package it was built with, so keep all NestedSet packages of an application on the same version.

```bash
dotnet add package Doka.EntityFrameworkCore.NestedSet
```

The command installs this package and `Doka.NestedSet`. The application also needs the adapter of its database, which brings this package on its own; for MySQL and MariaDB that is `Doka.EntityFrameworkCore.NestedSet.MySql`.

## Getting started

The example maps an unscoped folder hierarchy, registers the adapter inside the provider callback and creates a tree with one child.

```csharp
using Doka.EntityFrameworkCore.NestedSet;
using Microsoft.EntityFrameworkCore;

services.AddDbContext<ApplicationDbContext>(options => options
    .UseMySql(connectionString, serverVersion, mysql => mysql.UseNestedSets()));

var folders = context.NestedSet<Folder>();
var treeId = Guid.NewGuid();
var root = new Folder { Name = "Root" };
var documents = new Folder { Name = "Documents" };

await folders.InsertRootAsync(root, treeId, cancellationToken);
await folders.InsertChildAsync(documents, root.Id, cancellationToken);

public sealed class FolderConfiguration : IEntityTypeConfiguration<Folder>
{
    public void Configure(EntityTypeBuilder<Folder> builder)
    {
        builder.HasKey(folder => folder.Id);
        builder.Property(folder => folder.Name).HasMaxLength(256).IsRequired();
        builder.HasNestedSet(nestedSet => nestedSet
            .HasNodeKey(folder => folder.Id)
            .HasTreeId(folder => folder.TreeId)
            .HasParent(folder => folder.ParentId)
            .HasBounds(folder => folder.Left, folder => folder.Right)
            .HasDepth(folder => folder.Depth)
            .HasPosition(folder => folder.Position)
            .OrderBy(folder => folder.Name)
            .HasOrderMode(NestedSetOrderMode.Strict));
    }
}
```

## Examples

### Query a tree and the ancestors of a node

Queries resolve their anchor in SQL without loading it first, respect query filters and are not tracked; whole trees come in `Left` preorder.

```csharp
var matchingNodes = await folders
    .InTree(treeId)
    .Nodes
    .Where(folder => folder.Name.StartsWith("D"))
    .ToListAsync(cancellationToken);

var ancestors = await folders
    .AncestorsOf(documents.Id)
    .Where(folder => folder.Name == "Root")
    .ToListAsync(cancellationToken);
```

### Save tracked parent and order changes

A context that already has its own base class wraps its save; a changed sort field or parent then updates the hierarchy in the same transaction.

```csharp
public override Task<int> SaveChangesAsync(
    bool acceptAllChangesOnSuccess,
    CancellationToken cancellationToken = default)
{
    return this.SaveNestedSetChangesAsync(
        acceptAllChangesOnSuccess,
        token => base.SaveChangesAsync(false, token),
        cancellationToken);
}
```

### Validate and rebuild a tree

Repair reconstructs bounds, depth and position from the stored adjacency; it does not invent missing or ambiguous parents.

```csharp
var tree = folders.InTree(treeId);
var report = await tree.ValidateAsync(NestedSetValidationLevel.Full, cancellationToken);

if (!report.IsValid && (await tree.PlanRebuildAsync(cancellationToken)).CanRebuild)
{
    await tree.RebuildAsync(cancellationToken);
}
```

## Related packages

| Package | Purpose |
| --- | --- |
| [Doka.NestedSet](https://www.nuget.org/packages/Doka.NestedSet) | EF-independent node contracts, validated bounds and in-memory ancestry predicates. |
| [Doka.EntityFrameworkCore.NestedSet.MySql](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.MySql) | Runs the hierarchy on MySQL and MariaDB through `Doka.EntityFrameworkCore.MySql`. |
| [Doka.EntityFrameworkCore.NestedSet.Postgres](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.Postgres) | Runs the hierarchy on PostgreSQL through `Npgsql.EntityFrameworkCore.PostgreSQL`. |
| [Doka.EntityFrameworkCore.NestedSet.Sqlite](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.Sqlite) | Runs the hierarchy on SQLite through `Microsoft.EntityFrameworkCore.Sqlite`. |
| [Doka.EntityFrameworkCore.NestedSet.SqlServer](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.SqlServer) | Runs the hierarchy on SQL Server through `Microsoft.EntityFrameworkCore.SqlServer`. |

## Documentation

- [Repository README](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/README.md): the complete description of the data model, registration, queries, mutations, ordering and transactions.
- [Getting started](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/docs/getting-started.md): a first application with a hierarchy, from the entity to the migration.
- [Configuration](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/docs/configuration.md): structural roles, context integration, ordering and optional schema features.
- [Queries and mutations](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/docs/guides/queries-and-mutations.md): every query and structural operation of the facade.
- [Query composition](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/docs/guides/query-composition.md): several subtrees or ancestor paths in one deferred query.
- [Transactions and locking](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/docs/transactions-and-locking.md): transaction ownership, savepoints, tree locks and retries.
- [Upgrade between versions](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/docs/guides/upgrading.md): what an application changes when it moves to a newer version.
- [API reference](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/): every public type and member.

## Feedback and support

- [Issues](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/issues): defects, feature requests and usage questions.
- [SUPPORT.md](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/SUPPORT.md): the channel for each kind of request and what an actionable report contains.

## License

This package is licensed under the MIT License (SPDX identifier `MIT`); see [LICENSE](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/LICENSE).

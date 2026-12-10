# Doka.EntityFrameworkCore.NestedSet.MySql

This package runs the nested-set hierarchies of [Doka.EntityFrameworkCore.NestedSet](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet) on MySQL and MariaDB. It is for applications that use the `Doka.EntityFrameworkCore.MySql` EF Core provider and store trees such as folders, organizational units or user groups in ordinary entities. MySQL and MariaDB use the same adapter; the server-version profile of Doka selects the engine.

## Features

- Register with one call, `mysql.UseNestedSets()`, inside the `UseMySql(...)` callback.
- Read whole trees, subtrees and ancestor paths with indexed range queries on MySQL and MariaDB.
- Move, insert and delete nodes atomically while the registry row of each affected tree serializes concurrent writers.
- Use the optional `HasAncestorIndex()` with optimized ancestor readers built on the public source-binding and ordered-join APIs of Doka.
- Generate the structural indexes and the tree registry with ordinary EF Core migrations.

## Compatibility

| Package | .NET | EF Core | Doka.EntityFrameworkCore.MySql | Databases |
| --- | --- | --- | --- | --- |
| `11.x` | 11 (`net11.0`) | 11.0, from 11.0.1 | `[11.0.1,11.1.0)` | MySQL 8.4 and 9.7; MariaDB 10.11, 11.4, 11.8 and 12.3 |
| `10.x` | 10 (`net10.0`) | 10.0, from 10.0.16 | `[10.7.1,10.8.0)` | MySQL 8.4 and 9.7; MariaDB 10.11, 11.4, 11.8 and 12.3 |

Pomelo is not supported; MySQL and MariaDB work through `Doka.EntityFrameworkCore.MySql` only. Doka 11.0 limits EF Core Relational to `< 11.1.0`, Doka 10.7 to `< 10.1.0`.

## Installation

Prerequisites:

- A project that targets `net11.0` (`net10.0` for a 10.x version) and configures its `DbContext` with `UseMySql(...)` from `Doka.EntityFrameworkCore.MySql`.
- A MySQL or MariaDB server in one of the versions of the Compatibility table, with `utf8mb4` for Unicode identities.
- [Doka.EntityFrameworkCore.NestedSet](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet) and [Doka.NestedSet](https://www.nuget.org/packages/Doka.NestedSet) are installed transitively; the adapter requires exactly the common package of its own version, so keep all NestedSet packages of an application on the same version.

```bash
dotnet add package Doka.EntityFrameworkCore.NestedSet.MySql
```

The project file then contains a `PackageReference` to `Doka.EntityFrameworkCore.NestedSet.MySql`, and the restore adds the common packages and `Doka.EntityFrameworkCore.MySql`.

## Getting started

The example registers the adapter, maps a folder hierarchy and creates a tree with one child.

```csharp
using Doka.EntityFrameworkCore.MySql;
using Doka.EntityFrameworkCore.NestedSet;
using Microsoft.EntityFrameworkCore;

var serverVersion = MySqlServerVersion.MariaDb(new Version(12, 3, 0));

services.AddDbContext<ApplicationDbContext>(options => options
    .UseMySql(connectionString, serverVersion, mysql => mysql.UseNestedSets()));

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

### Keep other provider options in the same callback

Merge `UseNestedSets()` into an existing callback instead of replacing its migrations assembly, retry or other provider settings.

```csharp
options.UseMySql(connectionString, serverVersion, mysql =>
{
    mysql.MigrationsAssembly(typeof(ApplicationDbContext).Assembly.GetName().Name);
    mysql.UseNestedSets();
});
```

## Related packages

| Package | Purpose |
| --- | --- |
| [Doka.NestedSet](https://www.nuget.org/packages/Doka.NestedSet) | EF-independent node contracts, validated bounds and in-memory ancestry predicates. |
| [Doka.EntityFrameworkCore.NestedSet](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet) | The common EF Core engine: mapping, queries, query composition, mutations, ordering, transactions, validation and rebuild; installed transitively by every adapter. |
| [Doka.EntityFrameworkCore.NestedSet.Postgres](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.Postgres) | Runs the hierarchy on PostgreSQL through `Npgsql.EntityFrameworkCore.PostgreSQL`. |
| [Doka.EntityFrameworkCore.NestedSet.Sqlite](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.Sqlite) | Runs the hierarchy on SQLite through `Microsoft.EntityFrameworkCore.Sqlite`. |
| [Doka.EntityFrameworkCore.NestedSet.SqlServer](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.SqlServer) | Runs the hierarchy on SQL Server through `Microsoft.EntityFrameworkCore.SqlServer`. |

## Documentation

- [Repository README](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/README.md): the complete description of the data model, registration, queries, mutations, ordering and transactions.
- [Migrations and indexes](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/docs/guides/migrations.md): the generated indexes, the tree registry and the optional SafeMigrations integration.
- [Configuration](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/docs/configuration.md#current-query-capabilities): the optimized ancestor readers of this adapter.
- [API reference](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/): every public type and member.

## Feedback and support

- [Issues](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/issues): defects, feature requests and usage questions.
- [SUPPORT.md](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/SUPPORT.md): the channel for each kind of request and what an actionable report contains.

## License

This package is licensed under the MIT License (SPDX identifier `MIT`); see [LICENSE](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/LICENSE).

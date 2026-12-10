# Doka.NestedSet

This package provides nested-set bounds, node contracts and in-memory ancestry predicates without Entity Framework Core or a database provider. It is for code that works with already loaded hierarchy values, and it is the foundation of [Doka.EntityFrameworkCore.NestedSet](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet). Applications that store hierarchies in a database install one of the adapter packages instead.

## Features

- Validate nested-set intervals with `NestedSetBounds`: positive `long` coordinates, `Right > Left` and an even width.
- Compute width, descendant count and leaf state of a node from its bounds.
- Test strict containment between two intervals of the same tree.
- Describe nodes through the optional `INestedSetNode<TNodeKey, TTreeId>` and `IScopedNestedSetNode<TNodeKey, TTreeId, TScope>` contracts.
- Check `IsAncestorOf` and `IsDescendantOf` in memory, comparing the complete tree identity before the bounds.

## Compatibility

| Package | .NET |
| --- | --- |
| `11.x` | 11 (`net11.0`) |
| `10.x` | 10 (`net10.0`) |

The package depends on no other package.

## Installation

Prerequisites:

- A project that targets `net11.0` (`net10.0` for a 10.x version).

```bash
dotnet add package Doka.NestedSet
```

For database-backed hierarchies, install `Doka.EntityFrameworkCore.NestedSet.MySql`, `.Postgres`, `.Sqlite` or `.SqlServer` instead; each brings this package transitively.

## Getting started

The example validates two intervals of one tree and reads their relationship.

```csharp
using Doka.NestedSet;

var root = new NestedSetBounds(1, 6);
var child = new NestedSetBounds(2, 3);

var containsChild = root.Contains(child); // true
var rootWidth = root.Width; // 6
var descendantCount = root.DescendantCount; // 2 in a dense tree
var isLeaf = child.IsLeaf; // true
```

`Contains` is strict, so a node does not contain itself. Bounds carry no tree identity: both intervals must belong to the same tree.

## Examples

### Describe a node with the contract

An entity can expose its structural values through the optional interface; roots have depth zero and sibling positions start at zero.

```csharp
using Doka.NestedSet;

public sealed class Folder : INestedSetNode<long, Guid>
{
    public long Id { get; init; }
    public Guid TreeId { get; init; }
    public long Left { get; init; }
    public long Right { get; init; }
    public int Depth { get; init; }
    public long Position { get; init; }
}
```

### Compare two loaded nodes

For two loaded `Folder` nodes of the contract above, the predicates compare `TreeId` first and then the bounds, without database I/O.

```csharp
var isAncestor = rootFolder.IsAncestorOf(documentsFolder);
var isDescendant = documentsFolder.IsDescendantOf(rootFolder);
```

## Related packages

| Package | Purpose |
| --- | --- |
| [Doka.EntityFrameworkCore.NestedSet](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet) | The common EF Core engine: mapping, queries, query composition, mutations, ordering, transactions, validation and rebuild; installed transitively by every adapter. |
| [Doka.EntityFrameworkCore.NestedSet.MySql](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.MySql) | Runs the hierarchy on MySQL and MariaDB through `Doka.EntityFrameworkCore.MySql`. |
| [Doka.EntityFrameworkCore.NestedSet.Postgres](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.Postgres) | Runs the hierarchy on PostgreSQL through `Npgsql.EntityFrameworkCore.PostgreSQL`. |
| [Doka.EntityFrameworkCore.NestedSet.Sqlite](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.Sqlite) | Runs the hierarchy on SQLite through `Microsoft.EntityFrameworkCore.Sqlite`. |
| [Doka.EntityFrameworkCore.NestedSet.SqlServer](https://www.nuget.org/packages/Doka.EntityFrameworkCore.NestedSet.SqlServer) | Runs the hierarchy on SQL Server through `Microsoft.EntityFrameworkCore.SqlServer`. |

## Documentation

- [Repository README](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/README.md): the complete description of the data model, the EF Core integration and the operations.
- [Hierarchy model](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/docs/hierarchy-model.md): Scope, TreeId, parent, bounds, depth and position.
- [API reference](https://doka-labs.github.io/Doka.EntityFrameworkCore.NestedSet/): every public type and member.

## Feedback and support

- [Issues](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/issues): defects, feature requests and usage questions.
- [SUPPORT.md](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/SUPPORT.md): the channel for each kind of request and what an actionable report contains.

## License

This package is licensed under the MIT License (SPDX identifier `MIT`); see [LICENSE](https://github.com/doka-labs/Doka.EntityFrameworkCore.NestedSet/blob/main/LICENSE).

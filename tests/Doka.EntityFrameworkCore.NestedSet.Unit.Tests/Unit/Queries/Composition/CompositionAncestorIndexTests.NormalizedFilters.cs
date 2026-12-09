using System.Text.RegularExpressions;
using Doka.EntityFrameworkCore.NestedSet.Features.Queries;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public sealed partial class CompositionAncestorIndexTests
{
    /// <summary>
    /// Normalized filters match the explicit-root control without adding uncertain endpoint membership.
    /// </summary>
    /// <param name="engine">The configured relational translator.</param>
    /// <param name="operation">The source-preserving hierarchy filter.</param>
    /// <param name="ignoreFilters">Whether a rebound capture must retain query-wide modifier handling.</param>
    [Theory]
    [InlineData("MySql", "path", false)]
    [InlineData("MySql", "any", false)]
    [InlineData("MySql", "nearest", false)]
    [InlineData("MariaDb", "path", false)]
    [InlineData("MariaDb", "any", false)]
    [InlineData("MariaDb", "nearest", false)]
    [InlineData("Sqlite", "path", false)]
    [InlineData("Sqlite", "any", false)]
    [InlineData("Sqlite", "nearest", false)]
    [InlineData("PostgreSql", "path", false)]
    [InlineData("PostgreSql", "any", false)]
    [InlineData("PostgreSql", "nearest", false)]
    [InlineData("SqlServer", "path", false)]
    [InlineData("SqlServer", "any", false)]
    [InlineData("SqlServer", "nearest", false)]
    [InlineData("MySql", "path", true)]
    [InlineData("MySql", "any", true)]
    [InlineData("MySql", "nearest", true)]
    [InlineData("MariaDb", "path", true)]
    [InlineData("MariaDb", "any", true)]
    [InlineData("MariaDb", "nearest", true)]
    [InlineData("Sqlite", "path", true)]
    [InlineData("Sqlite", "any", true)]
    [InlineData("Sqlite", "nearest", true)]
    [InlineData("PostgreSql", "path", true)]
    [InlineData("PostgreSql", "any", true)]
    [InlineData("PostgreSql", "nearest", true)]
    [InlineData("SqlServer", "path", true)]
    [InlineData("SqlServer", "any", true)]
    [InlineData("SqlServer", "nearest", true)]
    public async Task TranslateNormalizedFilterSql_Normalized_FiltersRetainExplicitSourceSql(
        string engine,
        string operation,
        bool ignoreFilters
    )
    {
        // Arrange
        var options = NormalizedFilterOptions<IndexCompositionContext>(engine);
        await using var provider = SelectionServices(options);
        await using var context = new IndexCompositionContext(
            new DbContextOptionsBuilder<IndexCompositionContext>(options).UseInternalServiceProvider(provider)
                .Options);

        // Act
        var (expected, actual) = TranslateNormalizedFilterSql(context, operation, ignoreFilters);

        // Assert
        Assert.Equal(expected, actual);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    /// <summary>
    /// Doka also retains exact normalized visibility without opting into the optional ancestor index.
    /// </summary>
    /// <param name="engine">The configured Doka engine.</param>
    /// <param name="operation">The source-preserving hierarchy filter.</param>
    /// <param name="ignoreFilters">Whether the capture is rebound to a query-wide filter modifier.</param>
    [Theory]
    [InlineData("MySql", "path", false)]
    [InlineData("MySql", "any", false)]
    [InlineData("MySql", "nearest", false)]
    [InlineData("MariaDb", "path", false)]
    [InlineData("MariaDb", "any", false)]
    [InlineData("MariaDb", "nearest", false)]
    [InlineData("MySql", "path", true)]
    [InlineData("MySql", "any", true)]
    [InlineData("MySql", "nearest", true)]
    [InlineData("MariaDb", "path", true)]
    [InlineData("MariaDb", "any", true)]
    [InlineData("MariaDb", "nearest", true)]
    public async Task TranslateNormalizedFilterSql_NormalizedNonIndexedDoka_FiltersRetainExplicitSourceSql(
        string engine,
        string operation,
        bool ignoreFilters
    )
    {
        // Arrange
        var options = NormalizedFilterOptions<NonIndexedCompositionContext>(engine);
        await using var provider = SelectionServices(options);
        await using var context = new NonIndexedCompositionContext(
            new DbContextOptionsBuilder<NonIndexedCompositionContext>(options).UseInternalServiceProvider(provider)
                .Options);

        // Act
        var (expected, actual) = TranslateNormalizedFilterSql(context, operation, ignoreFilters);

        // Assert
        Assert.Equal(expected, actual);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    /// <summary>Configures the requested translator for a test-owned metadata-only context.</summary>
    private static DbContextOptions<TContext> NormalizedFilterOptions<TContext>(
        string engine
    )
        where TContext : DbContext
    {
        var connection = engine switch
        {
            "Sqlite" => "Data Source=:memory:",
            "PostgreSql" => "Host=localhost;Database=normalized_filters;Username=unused",
            _ => "Server=127.0.0.1;Database=normalized_filters;User ID=unused;Pooling=false",
        };

        return ModelCompatibilityDatabase.Options<TContext>(engine, connection);
    }

    /// <summary>Translates deferred and explicit-root controls after rebinding the same captured fact source.</summary>
    private static (string Expected, string Actual) TranslateNormalizedFilterSql(
        DbContext context,
        string operation,
        bool ignoreFilters
    )
    {
        var hierarchy =
            new NestedSetQuery<CompositionNode>(context, context.Model.FindEntityType(typeof(CompositionNode))!)
                .ForScope(Guid.Empty);

        IQueryable<SelectionFact> facts = context.Set<SelectionFact>();
        var explicitFacts = ignoreFilters
            ? facts.IgnoreQueryFilters()
            : facts;

        var selected = FactSelection(explicitFacts, (node, fact) => fact.NodeId == node.Id);

        var ordinary = hierarchy.SelectAncestorsOrSelf(

            // WHY: The test later replaces the captured source to prove filters follow the live closure value.
            // ReSharper disable once AccessToModifiedClosure
            node => facts.Any(fact => fact.NodeId == node.Id),
            (node, owner, distance) => new
            {
                Node = node,
                Owner = owner,
                Distance = distance,
            });

        // WHY: The control deliberately composes before EF extraction, as an already explicit source
        // did before deferral. Routing both sides through markers could hide identical extra membership.
        var explicitRoot = hierarchy.SelectNormalizedAncestors(
            selected,
            (node, owner, distance) => new
            {
                Node = node,
                Owner = owner,
                Distance = distance,
            },
            includeSelf: true);

        var queries = new[] { ordinary, explicitRoot }
            .Select((source, index) => operation switch
            {
                "path" => hierarchy.WherePathEdges(
                    source,
                    row => row.Owner,
                    row => row.Node,
                    (row, parent, child) => child.Id > 0,
                    normalized: index == 1),
                "any" => hierarchy.WhereAnyAncestorOrSelf(
                    source,
                    row => row.Node,
                    (row, owner) => owner.Id > 0,
                    normalized: index == 1),
                "nearest" => hierarchy.WhereNearestAncestorOrSelf(
                    source,
                    row => row.Node,
                    (row, owner) => owner.Id > 0,
                    (row, owner) => owner.Visible,
                    normalized: index == 1),
                _ => throw new ArgumentOutOfRangeException(nameof(operation)),
            })
            .Select(query => query.Select(row => row.Owner.Id))
            .ToArray();

        if (ignoreFilters)
        {
            facts = facts.IgnoreQueryFilters();
        }

        var actual = queries[0]
            .ToQueryString();

        var expected = queries[1]
            .ToQueryString();

        // WHY: The control composes before EF parameter extraction, so EF parameterizes a top-level
        // completion offset that the deferred path adds after extraction. Only that offset spelling differs.
        var offset = Regex.Match(expected, @"^DECLARE (?<name>@p\d*) int = 0;\r?\n", RegexOptions.Multiline);

        if (offset.Success)
        {
            expected = expected
                .Remove(offset.Index, offset.Length)
                .Replace($"OFFSET {offset.Groups["name"].Value} ROWS", "OFFSET 0 ROWS", StringComparison.Ordinal);
        }

        return (expected, actual);
    }

    /// <summary>Uses a distinct real EF model identity with the same roles and no ancestor-index annotation.</summary>
    private sealed class NonIndexedCompositionContext : DbContext
    {
        /// <summary>Initializes the test probe with its explicit dependencies.</summary>
        public NonIndexedCompositionContext(
            DbContextOptions<NonIndexedCompositionContext> options
        ) : base(options) { }

        /// <inheritdoc />
        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        )
        {
            var node = modelBuilder.Entity<CompositionNode>();
            node.ToTable("CompositionNonIndexedNodes");
            node.HasKey(entity => new
            {
                entity.Scope,
                entity.Id,
            });

            node
                .Property(entity => entity.Id)
                .ValueGeneratedNever();

            node.Property(entity => entity.Visible);
            node.HasQueryFilter(entity => entity.Visible);
            node.HasNestedSet(mapping => mapping
                .HasNodeKey(entity => entity.Id)
                .HasScope(entity => entity.Scope)
                .HasTreeId(entity => entity.TreeId)
                .HasParent(entity => entity.ParentId)
                .HasBounds(entity => entity.Left, entity => entity.Right)
                .HasDepth(entity => entity.Depth)
                .HasPosition(entity => entity.Position));

            var fact = modelBuilder.Entity<SelectionFact>();
            fact.HasKey(entity => entity.Id);
            fact.HasQueryFilter(entity => entity.Visible);
            fact
                .HasOne(entity => entity.Node)
                .WithMany()
                .HasForeignKey(entity => new
                {
                    entity.Scope,
                    Id = entity.NodeId,
                });
        }
    }
}

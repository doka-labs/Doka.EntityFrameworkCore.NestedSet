namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Exercises a required generated indexer flag together with a store-generated indexer identity.</summary>
internal sealed class AncestorIndexGeneratedBagContext : DbContext
{
    /// <summary>Identifies the fixed generated-key mapping independently of other dictionary hierarchies.</summary>
    internal const string Mapping = "AncestorIndexGeneratedBag";

    /// <summary>Uses the configured model and database connection.</summary>
    /// <param name="options">The exact Entity Framework options supplied by the fixture.</param>
    public AncestorIndexGeneratedBagContext(
        DbContextOptions<AncestorIndexGeneratedBagContext> options
    ) : base(options) { }

    /// <inheritdoc />
    protected override void OnModelCreating(
        ModelBuilder modelBuilder
    )
    {
        var node = modelBuilder.SharedTypeEntity<Dictionary<string, object?>>(Mapping);
        node.ToTable(Mapping);
        node
            .IndexerProperty<int>(NestedSetPropertyRoles.NodeKey)
            .ValueGeneratedOnAdd();

        node.IndexerProperty<Guid>(NestedSetPropertyRoles.TreeId);
        node.IndexerProperty<int?>(NestedSetPropertyRoles.Parent);
        node.IndexerProperty<long>(NestedSetPropertyRoles.Left);
        node.IndexerProperty<long>(NestedSetPropertyRoles.Right);
        node.IndexerProperty<int>(NestedSetPropertyRoles.Depth);
        node.IndexerProperty<long>(NestedSetPropertyRoles.Position);
        node
            .IndexerProperty<string?>(AncestorIndexMappedContext.Payload)
            .HasMaxLength(80);

        node.HasKey(NestedSetPropertyRoles.NodeKey);
        node.HasNestedSet(mapping => mapping
            .HasNodeKey(NestedSetPropertyRoles.NodeKey)
            .HasTreeId(NestedSetPropertyRoles.TreeId)
            .HasParent(NestedSetPropertyRoles.Parent)
            .HasBounds(NestedSetPropertyRoles.Left, NestedSetPropertyRoles.Right)
            .HasDepth(NestedSetPropertyRoles.Depth)
            .HasPosition(NestedSetPropertyRoles.Position)
            .HasAncestorIndex());
    }
}

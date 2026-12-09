using MappingNode = Doka.EntityFrameworkCore.NestedSet.Tests.HierarchyChangeDetectionModel.ProbeNode;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Distinguishes supported Parent relationships from implicit unique structural constraints.</summary>
public sealed class ParentRelationshipMappingTests
{
    /// <summary>The ordinary EF convention with a non-unique Parent index maps the Parent relationship.</summary>
    [Fact]
    public async Task For_NonUniqueParentRelationship_MapsTheParentForeignKey()
    {
        // Arrange
        await using var context = new ParentMappingContext(false);
        var metadata = context.Model.FindEntityType(typeof(MappingNode))!;

        // Act
        var mapping = NestedSetMapping<MappingNode, int, int>.For(context, metadata);

        // Assert
        var foreignKey = Assert.Single(metadata.GetForeignKeys());
        Assert.False(foreignKey.IsUnique);
        Assert.Equal(
            [nameof(MappingNode.Scope), nameof(MappingNode.ParentId)],
            foreignKey.Properties.Select(property => property.Name));

        Assert.Equal(nameof(MappingNode.ParentId), mapping.ParentProperty.Name);
        Assert.Equal(
            ConnectionState.Closed,
            context.Database.GetDbConnection()
                .State);
    }

    /// <summary>The ordinary EF one-to-one convention remains subject to the structural-index prohibition.</summary>
    [Fact]
    public async Task For_UniqueParentRelationship_IsRejected()
    {
        // Arrange
        await using var context = new ParentMappingContext(true);
        var metadata = context.Model.FindEntityType(typeof(MappingNode))!;

        // Act
        // WHY: Record.Exception runs the callback to completion before it returns, and the captured
        // disposable is disposed only after this call has returned.
        // ReSharper disable once AccessToDisposedClosure
        var error = Record.Exception(() => NestedSetMapping<MappingNode, int, int>.For(context, metadata));

        // Assert
        var foreignKey = Assert.Single(metadata.GetForeignKeys());
        Assert.True(foreignKey.IsUnique);
        Assert.Equal(
            [nameof(MappingNode.Scope), nameof(MappingNode.ParentId)],
            foreignKey.Properties.Select(property => property.Name));

        var rejection = Assert.IsType<InvalidOperationException>(error);
        Assert.Equal("Unique nested-set structural indexes and keys are unsupported.", rejection.Message);
        Assert.Equal(
            ConnectionState.Closed,
            context.Database.GetDbConnection()
                .State);
    }

    /// <summary>Uses EF's standard relationship convention with the same existing synthetic node model.</summary>
    private sealed class ParentMappingContext : DbContext, ITestModelVariant
    {
        private readonly bool _unique;

        /// <summary>Initializes the test probe with its explicit dependencies.</summary>
        public ParentMappingContext(
            bool unique
        )
        {
            _unique = unique;
        }

        /// <inheritdoc />
        object ITestModelVariant.ModelVariant => _unique;

        /// <inheritdoc />
        protected override void OnConfiguring(
            DbContextOptionsBuilder optionsBuilder
        ) => optionsBuilder
            .ConfigureTestWarnings()
            .UseSqlite("Data Source=:memory:", provider => provider.UseNestedSets())
            .ReplaceService<IModelCacheKeyFactory, TestModelCacheKeyFactory>();

        /// <inheritdoc />
        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        )
        {
            var node = modelBuilder.Entity<MappingNode>();
            node
                .Property(value => value.Id)
                .ValueGeneratedNever();

            node.Ignore(value => value.Children);
            node.Ignore(value => value.Owner);
            node.Ignore(value => value.ScopeOwner);
            node.HasNestedSet(value => value
                .HasScope(item => item.Scope)
                .HasTreeId(item => item.TreeId)
                .HasParent(item => item.ParentId)
                .OrderBy(item => item.Name));

            if (_unique)
            {
                // WHY: This is the normal one-to-one FK convention, without manually creating a unique index.
                node
                    .HasOne(value => value.Parent)
                    .WithOne()
                    .HasForeignKey<MappingNode>(value => new
                    {
                        value.Scope,
                        value.ParentId,
                    })
                    .HasPrincipalKey<MappingNode>(value => new
                    {
                        value.Scope,
                        value.Id,
                    })
                    .OnDelete(DeleteBehavior.Restrict);
            }
            else
            {
                node
                    .HasOne(value => value.Parent)
                    .WithMany()
                    .HasForeignKey(value => new
                    {
                        value.Scope,
                        value.ParentId,
                    })
                    .HasPrincipalKey(value => new
                    {
                        value.Scope,
                        value.Id,
                    })
                    .OnDelete(DeleteBehavior.Restrict);
            }
        }
    }
}

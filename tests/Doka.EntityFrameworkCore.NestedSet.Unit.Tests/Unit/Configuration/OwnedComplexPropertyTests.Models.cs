using System.ComponentModel.DataAnnotations.Schema;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public sealed partial class OwnedComplexPropertyTests
{
    /// <summary>A hierarchy node with an owned payload and an optional complex value.</summary>
    private sealed class OwnedComplexNode
    {
        /// <summary>Gets or sets the node key.</summary>
        public int Id { get; init; }

        /// <summary>Gets or sets the tree identity.</summary>
        public Guid TreeId { get; init; }

        /// <summary>Gets or sets the parent key.</summary>
        public int? ParentId { get; init; }

        /// <summary>Gets or sets the left bound.</summary>
        public long Left { get; init; }

        /// <summary>Gets or sets the right bound.</summary>
        public long Right { get; init; }

        /// <summary>Gets or sets the depth.</summary>
        public int Depth { get; init; }

        /// <summary>Gets or sets the sibling position.</summary>
        public long Position { get; init; }

        /// <summary>Gets or sets the owned payload.</summary>
        public OwnedComplexPayload Payload { get; init; } = new();

        /// <summary>Gets or sets a value mapped as a complex property of the node in one variant.</summary>
        public OwnedComplexAddress? Address { get; init; }
    }

    /// <summary>The owned payload of a node.</summary>
    private sealed class OwnedComplexPayload
    {
        /// <summary>Gets or sets a value mapped as a complex property of the payload in one variant.</summary>
        public OwnedComplexAddress? Address { get; set; }

        /// <summary>Gets the payload's own owned value.</summary>
        public OwnedComplexDetail Detail { get; } = new();
    }

    /// <summary>An owned type below the owned payload.</summary>
    private sealed class OwnedComplexDetail
    {
        /// <summary>Gets a value mapped as a complex property of the detail in one variant.</summary>
        [UsedImplicitly(ImplicitUseKindFlags.Assign)]
        public OwnedComplexAddress? Address { get; }
    }

    /// <summary>A value without identity.</summary>
    [ComplexType]
    [UsedImplicitly(ImplicitUseKindFlags.InstantiatedNoFixedConstructorSignature)]
    private sealed class OwnedComplexAddress
    {
        /// <summary>Gets or sets the text.</summary>
        public string Text { get; set; } = "";
    }

    /// <summary>Places the complex value according to the variant.</summary>
    private sealed class OwnedComplexContext : DbContext, ITestModelVariant
    {
        private readonly string _variant;

        /// <summary>Uses an in-memory SQLite connection and a model per variant.</summary>
        /// <param name="variant">The placement of the complex value.</param>
        public OwnedComplexContext(
            string variant
        ) : base(
            new DbContextOptionsBuilder<OwnedComplexContext>()
                .ConfigureTestWarnings()
                .UseSqlite("Data Source=:memory:", sqlite => sqlite.UseNestedSets())
                .ReplaceService<IModelCacheKeyFactory, TestModelCacheKeyFactory>()
                .Options)
        {
            _variant = variant;
        }

        /// <inheritdoc />
        object ITestModelVariant.ModelVariant => _variant;

        /// <inheritdoc />
        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        )
        {
            var node = modelBuilder.Entity<OwnedComplexNode>();
            node.HasNestedSet(nestedSet => nestedSet
                .HasNodeKey(entity => entity.Id)
                .HasTreeId(entity => entity.TreeId)
                .HasParent(entity => entity.ParentId)
                .HasBounds(entity => entity.Left, entity => entity.Right)
                .HasDepth(entity => entity.Depth)
                .HasPosition(entity => entity.Position));

            if (_variant == "entity-complex")
            {
                node.ComplexProperty(entity => entity.Address);
            }
            else
            {
                node.Ignore(entity => entity.Address);
            }

            node.OwnsOne(
                entity => entity.Payload,
                payload =>
                {
                    payload.OwnsOne(
                        value => value.Detail,
                        detail =>
                        {
                            if (_variant == "nested-owned")
                            {
                                // WHY: OwnedNavigationBuilder has no complex-property API before EF Core 12.
                                AddAddress(detail.OwnedEntityType);
                            }
                            else
                            {
                                detail.Ignore(value => value.Address);
                            }
                        });

                    if (_variant == "owned")
                    {
                        // WHY: OwnedNavigationBuilder has no complex-property API before EF Core 12.
                        AddAddress(payload.OwnedEntityType);
                    }
                    else
                    {
                        payload.Ignore(value => value.Address);
                    }
                });
        }

        /// <summary>Adds the complex value through mutable metadata.</summary>
        /// <param name="owned">The owned type that receives the complex property.</param>
        private static void AddAddress(
            IMutableEntityType owned
        )
        {
            var address = owned.FindComplexProperty(nameof(OwnedComplexPayload.Address))
                ?? owned.AddComplexProperty(nameof(OwnedComplexPayload.Address));

            _ = address.ComplexType.FindProperty(nameof(OwnedComplexAddress.Text))
                ?? address.ComplexType.AddProperty(nameof(OwnedComplexAddress.Text));
        }
    }
}

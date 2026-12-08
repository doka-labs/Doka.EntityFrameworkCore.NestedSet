namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public sealed partial class InputNavigationRollbackTests
{
    /// <summary>Provides real hierarchy and owned-payload metadata without opening a database connection.</summary>
    private sealed class RollbackContext : DbContext
    {
        /// <summary>Keeps all lifecycle transitions explicit during staging and rollback.</summary>
        internal RollbackContext()
        {
            ChangeTracker.AutoDetectChangesEnabled = false;
        }

        /// <inheritdoc />
        protected override void OnConfiguring(
            DbContextOptionsBuilder optionsBuilder
        ) => optionsBuilder.UseSqlite("Data Source=:memory:", provider => provider.UseNestedSets());

        /// <inheritdoc />
        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        )
        {
            modelBuilder
                .Entity<RollbackOwner>()
                .Property(value => value.Id)
                .ValueGeneratedNever();

            var node = modelBuilder.Entity<RollbackNode>();
            node
                .Property(value => value.Id)
                .ValueGeneratedNever();

            node.HasNestedSet(builder => builder
                .HasTreeId(value => value.TreeId)
                .HasParent(value => value.ParentId));

            node
                .HasOne(value => value.Parent)
                .WithMany(value => value.Children)
                .HasForeignKey(value => value.ParentId)
                .OnDelete(DeleteBehavior.Restrict);

            node.OwnsOne(
                value => value.Payload,
                payload =>
                {
                    payload.WithOwner(value => value.Root);

                    // WHY: An owned payload may reference an ordinary principal, but that principal cannot
                    // expose an inverse collection of the owned type. This is a valid unidirectional EF mapping.
                    payload
                        .HasOne(value => value.Owner)
                        .WithMany()
                        .HasForeignKey(value => value.OwnerId)
                        .OnDelete(DeleteBehavior.Restrict);
                });
        }
    }

    /// <summary>Retains caller-owned nullable input collections and an optional owned payload.</summary>
    private sealed class RollbackNode : INestedSetNode<int, Guid>
    {
        /// <summary>Gets or initializes the optional direct-parent key.</summary>
        public int? ParentId { get; init; }

        /// <summary>Gets or initializes the non-owned parent reference initialized only by actual EF fixup.</summary>
        public RollbackNode? Parent { get; init; }

        /// <summary>Gets or sets the caller's nullable non-owned collection storage.</summary>
        public List<RollbackNode>? Children { get; set; }

        /// <summary>Gets or initializes the owned payload whose foreign references have separate validation.</summary>
        public RollbackPayload? Payload { get; init; }

        /// <inheritdoc />
        public int Id { get; init; }

        /// <inheritdoc />
        public Guid TreeId { get; init; }

        /// <inheritdoc />
        public long Left { get; init; }

        /// <inheritdoc />
        public long Right { get; init; }

        /// <inheritdoc />
        public int Depth { get; init; }

        /// <inheritdoc />
        public long Position { get; init; }
    }

    /// <summary>Distinguishes owned graph membership from ordinary, caller-owned payload references.</summary>
    private sealed class RollbackPayload
    {
        /// <summary>Gets or sets the ownership back-reference.</summary>
        public RollbackNode? Root { get; set; }

        /// <summary>Gets or initializes the ordinary FK whose business value is never reset by rollback.</summary>
        public int? OwnerId { get; init; }

        /// <summary>
        /// Gets or initializes the non-owned reference rejected when populated before graph validation.
        /// </summary>
        public RollbackOwner? Owner { get; init; }

        /// <summary>Gets or sets ordinary application payload preserved by both cleanup paths.</summary>
        public string Value { get; set; } = "Caller payload";
    }

    /// <summary>Provides an unrelated tracked principal for native owned-payload FK fixup.</summary>
    private sealed class RollbackOwner
    {
        /// <summary>Gets or initializes the fixed principal identity.</summary>
        public int Id { get; init; }
    }
}

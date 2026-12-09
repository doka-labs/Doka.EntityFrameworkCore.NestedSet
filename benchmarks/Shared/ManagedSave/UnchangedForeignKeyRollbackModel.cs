namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Provides the ordinary foreign-key rollback model shared by unit tests and managed-save benchmarks.</summary>
internal static class UnchangedForeignKeyRollbackModel
{
    /// <summary>Uses actual hierarchy metadata and ordinary nullable FKs without opening SQLite.</summary>
    internal class RollbackContext : DbContext
    {
        /// <summary>Keeps raw callback edits distinct from the native identities installed by public setters.</summary>
        internal RollbackContext()
        {
            // WHY: No context in this model overrides DbContext.ChangeTracker, so the call reaches EF's own
            // implementation before any derived constructor runs.
            // ReSharper disable once VirtualMemberCallInConstructor
            ChangeTracker.AutoDetectChangesEnabled = false;
        }

        /// <summary>Uses the caller-owned provider graph for isolated functional and benchmark fixtures.</summary>
        /// <param name="options">The completed SQLite options and explicitly owned provider services.</param>
        internal RollbackContext(
            DbContextOptions<RollbackContext> options
        ) : base(options)
        {
            // WHY: No context in this model overrides DbContext.ChangeTracker, so the call reaches EF's own
            // implementation before any derived constructor runs.
            // ReSharper disable once VirtualMemberCallInConstructor
            ChangeTracker.AutoDetectChangesEnabled = false;
        }

        /// <summary>Gets whether two ordinary FKs share a non-key scope member on the dependent.</summary>
        protected virtual bool CompositeOwner => false;

        /// <summary>Gets whether the ordinary owner relationship is unique instead of a collection.</summary>
        protected virtual bool UniqueOwner => false;

        /// <summary>Gets whether ordinary principal identities use EF's actual temporary generator.</summary>
        protected virtual bool GeneratedOwner => false;

        /// <inheritdoc />
        protected override void OnConfiguring(
            DbContextOptionsBuilder optionsBuilder
        ) => optionsBuilder.UseSqlite("Data Source=:memory:", provider => provider.UseNestedSets());

        /// <inheritdoc />
        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        )
        {
            var owner = modelBuilder.Entity<RollbackOwner>();

            if (CompositeOwner)
            {
                owner.HasKey(value => new
                {
                    value.Scope,
                    value.Id,
                });
            }

            if (GeneratedOwner)
            {
                owner
                    .Property(value => value.Id)
                    .ValueGeneratedOnAdd();
            }
            else
            {
                owner
                    .Property(value => value.Id)
                    .ValueGeneratedNever();
            }

            var node = modelBuilder.Entity<RollbackNode>();
            node
                .Property(value => value.Id)
                .ValueGeneratedNever();

            node.HasNestedSet(builder => builder
                .HasTreeId(value => value.TreeId)
                .HasParent(value => value.ParentId)
                .OrderBy(value => value.Name));

            var reference = node.HasOne(value => value.Owner);

            if (UniqueOwner)
            {
                owner.Ignore(value => value.Nodes);
                owner.Ignore(value => value.ReviewNodes);
                node.Ignore(value => value.Reviewer);
                node.Ignore(value => value.ReviewerId);
                reference
                    .WithOne(value => value.UniqueNode)
                    .HasForeignKey<RollbackNode>(value => new
                    {
                        value.OwnerScope,
                        value.OwnerId,
                    })
                    .OnDelete(DeleteBehavior.Restrict);
            }
            else
            {
                owner.Ignore(value => value.UniqueNode);

                if (CompositeOwner)
                {
                    reference
                        .WithMany(value => value.Nodes)
                        .HasForeignKey(value => new
                        {
                            value.OwnerScope,
                            value.OwnerId,
                        })
                        .OnDelete(DeleteBehavior.Restrict);

                    // WHY: The shared scope is ordinary non-key payload on this hierarchy node. Repairing one
                    // FK component must also preserve the other installed tuple and its independent reference.
                    node
                        .HasOne(value => value.Reviewer)
                        .WithMany(value => value.ReviewNodes)
                        .HasForeignKey(value => new
                        {
                            value.OwnerScope,
                            value.ReviewerId,
                        })
                        .OnDelete(DeleteBehavior.Restrict);
                }
                else
                {
                    owner.Ignore(value => value.ReviewNodes);
                    node.Ignore(value => value.OwnerScope);
                    node.Ignore(value => value.Reviewer);
                    node.Ignore(value => value.ReviewerId);
                    reference
                        .WithMany(value => value.Nodes)
                        .HasForeignKey(value => value.OwnerId)
                        .OnDelete(DeleteBehavior.Restrict);
                }
            }
        }
    }

    /// <summary>Separates ordinary principal identity, current collections and unique relationship storage.</summary>
    internal sealed class RollbackOwner
    {
        /// <summary>Gets or initializes the ordinary principal scope used only by composite mappings.</summary>
        public int Scope { get; init; } = 7;

        /// <summary>Gets or initializes the fixed or generated ordinary principal key.</summary>
        public int Id { get; init; }

        /// <summary>Gets ordered CLR membership independently of EF's native reference set.</summary>
        public List<RollbackNode> Nodes { get; } = [];

        /// <summary>Gets members of the second relationship sharing the dependent's ordinary scope.</summary>
        public List<RollbackNode> ReviewNodes { get; } = [];

        /// <summary>Gets or sets the optional dependent in the unique relationship control.</summary>

        // WHY: The unit tests, which link this file, assign it after construction.
        // ReSharper disable once PropertyCanBeMadeInitOnly.Global
        public RollbackNode? UniqueNode { get; set; }
    }

    /// <summary>Provides unchanged ordinary FK payload beside a marked hierarchy ordering candidate.</summary>
    internal sealed class RollbackNode : INestedSetNode<int, Guid>
    {
        /// <summary>Gets or initializes the independent hierarchy parent key.</summary>
        public int? ParentId { get; init; }

        /// <summary>Gets or sets the ordinary domain ordering criterion marked before snapshot capture.</summary>
        public string Name { get; set; } = "Before";

        /// <summary>Gets or sets the shared, nullable ordinary FK scope, independent of hierarchy identity.</summary>

        // WHY: The unit tests, which link this file, assign it after construction.
        // ReSharper disable once PropertyCanBeMadeInitOnly.Global
        public int? OwnerScope { get; set; } = 7;

        /// <summary>Gets or sets the nullable owner-key component.</summary>
        public int? OwnerId { get; set; }

        /// <summary>Gets or initializes the current ordinary owner reference.</summary>
        public RollbackOwner? Owner { get; init; }

        /// <summary>Gets or initializes the second ordinary owner-key component sharing OwnerScope.</summary>
        public int? ReviewerId { get; init; }

        /// <summary>Gets or initializes the independent second ordinary principal reference.</summary>
        public RollbackOwner? Reviewer { get; init; }

        /// <inheritdoc />
        public int Id { get; init; }

        /// <inheritdoc />
        public Guid TreeId { get; init; } = Guid.NewGuid();

        /// <inheritdoc />
        public long Left { get; init; } = 1;

        /// <inheritdoc />
        public long Right { get; init; } = 2;

        /// <inheritdoc />
        public int Depth { get; init; }

        /// <inheritdoc />
        public long Position { get; init; }
    }
}

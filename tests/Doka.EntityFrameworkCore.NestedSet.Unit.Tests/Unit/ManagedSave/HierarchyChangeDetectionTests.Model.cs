using static Doka.EntityFrameworkCore.NestedSet.Tests.HierarchyChangeDetectionModel;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public sealed partial class HierarchyChangeDetectionTests
{
    /// <summary>Changes one role through its CLR member while automatic detection remains disabled.</summary>
    private static void ChangeRole(
        ProbeNode node,
        string propertyName
    )
    {
        switch (propertyName)
        {
            case nameof(ProbeNode.Id): node.Id++; break;
            case nameof(ProbeNode.Scope): node.Scope++; break;
            case nameof(ProbeNode.TreeId): node.TreeId = Guid.NewGuid(); break;
            case nameof(ProbeNode.ParentId): node.ParentId = 42; break;
            case nameof(ProbeNode.Left): node.Left++; break;
            case nameof(ProbeNode.Right): node.Right++; break;
            case nameof(ProbeNode.Depth): node.Depth++; break;
            case nameof(ProbeNode.Position): node.Position++; break;
            case nameof(ProbeNode.Name): node.Name = "Bravo"; break;
            default: throw new ArgumentOutOfRangeException(nameof(propertyName));
        }
    }

    /// <summary>Omits collection relationship snapshots while preserving notification-based FK fixup.</summary>
    private sealed class NotificationContext : ProbeContext
    {
        /// <inheritdoc />
        protected override ChangeTrackingStrategy TrackingStrategy
            => ChangeTrackingStrategy.ChangingAndChangedNotifications;
    }

    /// <summary>Maps a concrete TPC subtype while retaining its base-declared application relationship.</summary>
    private sealed class InheritedScopeContext : DbContext
    {
        /// <summary>Keeps all test edits unmarked until the hierarchy probe inspects them.</summary>
        internal InheritedScopeContext()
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
            var root = modelBuilder.Entity<InheritedScopeBase>();
            root.UseTpcMappingStrategy();
            root.HasKey(value => value.Id);
            root
                .Property(value => value.Id)
                .ValueGeneratedNever();

            root
                .HasOne(value => value.ScopeOwner)
                .WithMany(value => value.Nodes)
                .HasForeignKey(value => value.Scope)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder
                .Entity<InheritedScopeOwner>()
                .Property(value => value.Id)
                .ValueGeneratedNever();

            var node = modelBuilder.Entity<InheritedScopeNode>();
            node.ToTable("InheritedScopeNodes");
            node.HasNestedSet(builder => builder
                .HasNodeKey(value => value.Id)
                .HasScope(value => value.Scope)
                .HasTreeId(value => value.TreeId)
                .HasParent(value => value.ParentId)
                .HasBounds(value => value.Left, value => value.Right)
                .HasDepth(value => value.Depth)
                .HasPosition(value => value.Position));

            modelBuilder
                .Entity<OrdinaryScopeNode>()
                .ToTable("OrdinaryScopeNodes");
        }
    }

    /// <summary>Declares the scope FK outside the concrete hierarchy's own EF metadata.</summary>
    private abstract class InheritedScopeBase
    {
        /// <summary>Gets or initializes the inherited application key.</summary>
        public int Id { get; init; }

        /// <summary>Gets or initializes the inherited FK reused as the concrete hierarchy's scope role.</summary>
        public int Scope { get; init; }

        /// <summary>Gets or sets the inherited principal reference.</summary>
        public InheritedScopeOwner? ScopeOwner { get; set; }
    }

    /// <summary>Owns the base-declared collection without being a configured hierarchy entity itself.</summary>
    private sealed class InheritedScopeOwner
    {
        /// <summary>Gets or initializes the scope principal's fixed key.</summary>
        public int Id { get; init; }

        /// <summary>Gets or sets unrelated application payload that must remain undetected.</summary>
        public string Payload { get; set; } = string.Empty;

        /// <summary>Gets the inherited dependents whose FK contributes to concrete hierarchy scope.</summary>
        public List<InheritedScopeBase> Nodes { get; } = [];
    }

    /// <summary>Represents a supported concrete TPC hierarchy with inherited key and scope.</summary>
    private sealed class InheritedScopeNode : InheritedScopeBase
    {
        /// <summary>Gets or initializes the containing tree identity.</summary>
        public Guid TreeId { get; init; }

        /// <summary>Gets or initializes the optional direct parent key.</summary>
        public int? ParentId { get; init; }

        /// <summary>Gets or initializes the inclusive left boundary.</summary>
        public long Left { get; init; }

        /// <summary>Gets or initializes the inclusive right boundary.</summary>
        public long Right { get; init; }

        /// <summary>Gets or initializes the number of ancestors.</summary>
        public int Depth { get; init; }

        /// <summary>Gets or initializes the zero-based sibling position.</summary>
        public long Position { get; init; }
    }

    /// <summary>Shares the inherited application relationship without any nested-set configuration.</summary>
    private sealed class OrdinaryScopeNode : InheritedScopeBase;
}

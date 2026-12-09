using System.Collections.ObjectModel;
using System.ComponentModel;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Provides the hierarchy-detection probe model shared by unit tests and managed-save benchmarks.</summary>
internal static class HierarchyChangeDetectionModel
{
    /// <summary>Creates a stable synthetic hierarchy node without opening a database connection.</summary>
    internal static ProbeNode CreateNode(
        int id = 1
    ) => new()
    {
        Id = id,
        Scope = 7,
        TreeId = Guid.Parse("a1f7cde9-bd9f-4b39-b6a3-e0b23dac9264"),
        Left = 1,
        Right = 2,
        Name = "Alpha",
    };

    /// <summary>Fails immediately if a typed equality optimization bypasses EF's null guards.</summary>
    private static bool CompareNonNullText(
        string? left,
        string? right
    )
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        return string.Equals(left, right, StringComparison.Ordinal);
    }

    /// <summary>Provides ordinary snapshot tracking with caller-controlled change detection.</summary>
    internal sealed class SnapshotContext : ProbeContext
    {
        /// <summary>Uses an unopened SQLite connection for ordinary read-only tracker probes.</summary>
        internal SnapshotContext() { }

        /// <summary>Accepts the externally configured options required by EF's real context pool.</summary>
        public SnapshotContext(
            DbContextOptions<SnapshotContext> options
        ) : base(options) { }
    }

    /// <summary>Uses the real SQLite provider services exclusively for in-memory tracking probes.</summary>
    internal abstract class ProbeContext : DbContext
    {
        /// <summary>Disables automatic detection before any tracked test state is created.</summary>
        protected ProbeContext()
        {
            // WHY: No context in this model overrides DbContext.ChangeTracker, so the call reaches EF's own
            // implementation before any derived constructor runs.
            // ReSharper disable once VirtualMemberCallInConstructor
            ChangeTracker.AutoDetectChangesEnabled = false;
        }

        /// <summary>Preserves externally configured pool options while disabling automatic detection.</summary>
        protected ProbeContext(
            DbContextOptions options
        ) : base(options)
        {
            // WHY: No context in this model overrides DbContext.ChangeTracker, so the call reaches EF's own
            // implementation before any derived constructor runs.
            // ReSharper disable once VirtualMemberCallInConstructor
            ChangeTracker.AutoDetectChangesEnabled = false;
        }

        /// <summary>Gets the entity-specific strategy whose relationship snapshot contract is exercised.</summary>

        // WHY: The unit tests, which link this file, override the strategy with notification variants.
        // ReSharper disable once VirtualMemberNeverOverridden.Global
        protected virtual ChangeTrackingStrategy TrackingStrategy => ChangeTrackingStrategy.Snapshot;

        /// <inheritdoc />
        protected override void OnConfiguring(
            DbContextOptionsBuilder optionsBuilder
        )
        {
            if (!optionsBuilder.IsConfigured)
            {
                optionsBuilder.UseSqlite("Data Source=:memory:", provider => provider.UseNestedSets());
            }
        }

        /// <inheritdoc />
        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        )
        {
            var node = modelBuilder.Entity<ProbeNode>();
            node.HasChangeTrackingStrategy(TrackingStrategy);
            node
                .Property(value => value.Id)
                .ValueGeneratedNever();

            node
                .Property(value => value.Name)
                .Metadata
                .SetValueComparer(
                    new ValueComparer<string>(
                        (left, right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase),
                        value => StringComparer.OrdinalIgnoreCase.GetHashCode(value),
                        value => value));

            node.HasNestedSet(builder => builder
                .HasScope(value => value.Scope)
                .HasTreeId(value => value.TreeId)
                .HasParent(value => value.ParentId)
                .OrderBy(value => value.Name));

            node
                .HasOne(value => value.Parent)
                .WithMany(value => value.Children)
                .HasPrincipalKey(value => new
                {
                    value.Scope,
                    value.Id,
                })
                .HasForeignKey(value => new
                {
                    value.Scope,
                    value.ParentId,
                })
                .OnDelete(DeleteBehavior.Restrict);

            node
                .HasOne(value => value.Owner)
                .WithMany()
                .HasForeignKey(value => value.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);

            node
                .HasOne(value => value.ScopeOwner)
                .WithMany(value => value.ScopeNodes)
                .HasForeignKey(value => value.Scope)
                .OnDelete(DeleteBehavior.Restrict);

            var owner = modelBuilder.Entity<ProbeOwner>();
            owner
                .Property(value => value.Id)
                .ValueGeneratedNever();

            owner.Property<int>("ShadowOrder");
            owner
                .Property(value => value.StrictText)
                .Metadata
                .SetValueComparer(
                    new ValueComparer<string?>(
                        (left, right) => CompareNonNullText(left, right),
                        value => value == null
                            ? 0
                            : StringComparer.Ordinal.GetHashCode(value),
                        value => value));
        }
    }

    /// <summary>Models an unrelated tracked principal whose payload must remain outside hierarchy detection.</summary>
    internal sealed class ProbeOwner
    {
        /// <summary>Gets or initializes the fixed application-owned primary key.</summary>
        public int Id { get; init; }

        /// <summary>Gets or sets a scalar unrelated to all hierarchy roles.</summary>

        // WHY: The unit tests, which link this file, assign it after construction.
        // ReSharper disable once PropertyCanBeMadeInitOnly.Global
        public string Payload { get; set; } = string.Empty;

        /// <summary>Gets or sets an optional scalar whose custom equality rejects null arguments.</summary>

        // WHY: The unit tests, which link this file, assign it after construction.
        // ReSharper disable once PropertyCanBeMadeInitOnly.Global
        public string? StrictText { get; set; }

        /// <summary>Gets the nodes whose configured hierarchy scope references this application principal.</summary>
        public ICollection<ProbeNode> ScopeNodes { get; } = new List<ProbeNode>();
    }

    /// <summary>Supports both snapshot and notification strategies with the same hierarchy role mapping.</summary>
    internal sealed class ProbeNode : IScopedNestedSetNode<int, Guid, int>, INotifyPropertyChanging,
        INotifyPropertyChanged
    {
        /// <summary>Raises both EF notification stages around an actual CLR value transition.</summary>
        private void Set<TValue>(
            ref TValue field,
            TValue value,
            string propertyName
        )
        {
            if (EqualityComparer<TValue>.Default.Equals(field, value))
            {
                return;
            }

            PropertyChanging?.Invoke(this, new PropertyChangingEventArgs(propertyName));
            field = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        // WHY: The unit tests, which link this file, assign these notifying properties after construction.
        // ReSharper disable PropertyCanBeMadeInitOnly.Global
        /// <summary>Gets or sets the optional direct parent's node key.</summary>
        public int? ParentId { get; set => Set(ref field, value, nameof(ParentId)); }

        /// <summary>Gets or sets the configured domain ordering criterion.</summary>
        public string Name { get; set => Set(ref field, value, nameof(Name)); } = string.Empty;

        /// <summary>Gets or sets payload excluded from the hierarchy-role probe.</summary>
        public string Payload { get; set => Set(ref field, value, nameof(Payload)); } = string.Empty;

        /// <summary>Gets or sets an unrelated principal key excluded from structural roles.</summary>
        public int? OwnerId { get; set => Set(ref field, value, nameof(OwnerId)); }

        /// <summary>Gets or sets the unrelated tracked principal.</summary>
        public ProbeOwner? Owner { get; set => Set(ref field, value, nameof(Owner)); }

        /// <summary>Gets or sets the principal whose key occupies the hierarchy's scope role.</summary>
        public ProbeOwner? ScopeOwner { get; set => Set(ref field, value, nameof(ScopeOwner)); }

        /// <summary>Gets or sets the parent reference whose CLR edits precede snapshot fixup.</summary>
        public ProbeNode? Parent { get; set => Set(ref field, value, nameof(Parent)); }

        /// <summary>Gets or sets the direct children with notification support when the strategy requires it.</summary>
        public ObservableCollection<ProbeNode>? Children
        {
            get;
            set => Set(ref field, value, nameof(Children));
        } = [];

        /// <inheritdoc />
        public event PropertyChangedEventHandler? PropertyChanged;

        /// <inheritdoc />
        public event PropertyChangingEventHandler? PropertyChanging;

        /// <inheritdoc />
        public int Id { get; set => Set(ref field, value, nameof(Id)); }

        /// <inheritdoc />
        public int Scope { get; set => Set(ref field, value, nameof(Scope)); }

        /// <inheritdoc />
        public Guid TreeId { get; set => Set(ref field, value, nameof(TreeId)); }

        /// <inheritdoc />
        public long Left { get; set => Set(ref field, value, nameof(Left)); }

        /// <inheritdoc />
        public long Right { get; set => Set(ref field, value, nameof(Right)); }

        /// <inheritdoc />
        public int Depth { get; set => Set(ref field, value, nameof(Depth)); }

        /// <inheritdoc />
        public long Position { get; set => Set(ref field, value, nameof(Position)); }

        // ReSharper restore PropertyCanBeMadeInitOnly.Global
    }
}

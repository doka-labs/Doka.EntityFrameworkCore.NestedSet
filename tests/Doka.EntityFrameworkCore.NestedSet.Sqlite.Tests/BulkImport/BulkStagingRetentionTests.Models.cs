using Doka.NestedSet;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Doka.EntityFrameworkCore.NestedSet.Tests.Sqlite;

public sealed partial class BulkStagingRetentionTests
{
    /// <summary>Maps a shadow scope to exercise ownership before the first graph callback.</summary>
    private sealed class ShadowStagingContext : NestedSetDbContext
    {
        /// <summary>Uses the configured model and database connection.</summary>
        /// <param name="options">The exact Entity Framework options supplied by the fixture.</param>
        public ShadowStagingContext(
            DbContextOptions<ShadowStagingContext> options
        ) : base(options) { }

        /// <inheritdoc />
        protected override void OnModelCreating(
            ModelBuilder builder
        )
        {
            var node = builder.Entity<StagingNode>();
            node.ToTable("ShadowStagingRetentionNodes");
            node.Ignore(value => value.Scope);
            node.Ignore(value => value.Payload);
            node.Ignore(value => value.FailGetter);
            node.Ignore(value => value.FailSetter);
            node
                .Property(value => value.Id)
                .ValueGeneratedNever();

            node
                .Property(value => value.Version)
                .HasDefaultValue(0)
                .ValueGeneratedOnAddOrUpdate();

            node
                .Property<int>("ShadowScope")
                .Metadata
                .SetValueComparer(
                    new ValueComparer<int>(
                        (left, right) => SameShadowScope(left, right),
                        value => value,
                        value => value));

            node.HasKey("ShadowScope", nameof(StagingNode.Id));
            node.HasNestedSet(set => set
                .HasNodeKey(value => value.Id)
                .HasTreeId(value => value.TreeId)
                .HasScope("ShadowScope")
                .HasParent(value => value.ParentId));

            builder
                .Entity<StagingMarker>()
                .ToTable("ShadowStagingRetentionMarkers");
        }
    }

    /// <summary>Maps accessor modes explicitly so the regression exercises application CLR callbacks.</summary>
    private sealed class StagingContext : NestedSetDbContext
    {
        /// <summary>Uses the isolated SQLite database configuration.</summary>
        internal StagingContext(
            DbContextOptions<StagingContext> options
        ) : base(options) { }

        /// <inheritdoc />
        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        )
        {
            var node = modelBuilder.Entity<StagingNode>();
            node.ToTable("StagingRetentionNodes");
            node
                .Property(value => value.Id)
                .ValueGeneratedNever();

            node.HasAlternateKey(value => value.Alias);
            node
                .Property(value => value.Left)
                .UsePropertyAccessMode(PropertyAccessMode.Property);

            node
                .Property(value => value.Version)
                .HasDefaultValue(0)
                .ValueGeneratedOnAddOrUpdate()
                .UsePropertyAccessMode(PropertyAccessMode.Property);

            node.Ignore(value => value.FailGetter);
            node.Ignore(value => value.FailSetter);
            node.HasNestedSet(builder => builder
                .HasTreeId(value => value.TreeId)
                .HasScope(value => value.Scope)
                .HasParent(value => value.ParentId));

            node.OwnsOne(
                value => value.Payload,
                payload => payload
                    .HasOne(value => value.Foreign)
                    .WithMany());

            modelBuilder
                .Entity<StagingMarker>()
                .ToTable("StagingRetentionMarkers");

            modelBuilder
                .Entity<StagingForeign>()
                .ToTable("StagingRetentionForeigns");
        }
    }

    /// <summary>Provides one-shot failures that permit exact rollback after their first invocation.</summary>
    private sealed class StagingNode : IScopedNestedSetNode<int, Guid, int>
    {
        /// <summary>Gets or initializes the secondary identity used to exercise partially installed key maps.</summary>
        public string Alias { get; init; } = "input";

        /// <summary>Gets or initializes the nullable parent identity.</summary>
        public int? ParentId { get; init; }

        /// <summary>
        /// Gets or initializes an optional owned payload whose lifecycle belongs to the input aggregate.
        /// </summary>
        public StagingPayload? Payload { get; init; }

        /// <summary>Gets or sets whether the next generated getter throws.</summary>
        public bool FailGetter { get; set; }

        /// <summary>Gets or sets whether the next left-bound assignment throws.</summary>
        public bool FailSetter { get; set; }

        /// <summary>Gets or sets the generated value whose initial capture can fail.</summary>
        public int Version
        {
            get
            {
                if (FailGetter)
                {
                    FailGetter = false;

                    throw new InjectedCommandException();
                }

                return field;
            }

            // WHY: EF writes the generated value through this setter (PropertyAccessMode.Property) after the insert.
            // ReSharper disable once PropertyCanBeMadeInitOnly.Local
            set;
        }

        /// <inheritdoc />
        public int Id { get; init; }

        /// <inheritdoc />
        public Guid TreeId { get; init; }

        /// <summary>Gets or initializes the configured scope.</summary>
        public int Scope { get; init; }

        /// <inheritdoc />
        public long Left
        {
            get;

            // WHY: The import writes Left through this setter (PropertyAccessMode.Property); it injects the failure.
            // ReSharper disable once PropertyCanBeMadeInitOnly.Local
            set
            {
                if (FailSetter)
                {
                    FailSetter = false;

                    throw new InjectedCommandException();
                }

                field = value;
            }
        }

        /// <inheritdoc />
        public long Right { get; init; }

        /// <inheritdoc />
        public int Depth { get; init; }

        /// <inheritdoc />
        public long Position { get; init; }
    }

    /// <summary>Provides a separately tracked owned child in the partial insertion graph.</summary>
    [UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
    private sealed class StagingPayload
    {
        /// <summary>Gets or sets ordinary caller-owned payload.</summary>
        public string Label { get; set; } = string.Empty;

        /// <summary>Gets or initializes a non-owned navigation whose populated graph must be rejected.</summary>
        public StagingForeign? Foreign { get; init; }
    }

    /// <summary>Provides foreign application data outside the explicit hierarchy aggregate.</summary>
    private sealed class StagingForeign
    {
        /// <summary>Gets or initializes its conventional application identity.</summary>
        public int Id { get; init; }
    }

    /// <summary>Keeps unrelated context-owned tracking alive while the failed input is collected.</summary>
    private sealed class StagingMarker
    {
        /// <summary>Gets or initializes the application-owned identity.</summary>
        public int Id { get; init; }

        /// <summary>Gets or sets application payload persisted after an import failure.</summary>
        public string Name { get; set; } = string.Empty;
    }
}

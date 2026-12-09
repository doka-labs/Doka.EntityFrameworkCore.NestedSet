namespace Doka.EntityFrameworkCore.NestedSet.Benchmarks;

/// <summary>
/// Provides the original assigned-key, scoped, custom-bound hierarchy shape for disconnected measurements.
/// </summary>
internal static class TrackingHierarchy
{
    /// <summary>Installs every role explicitly so the benchmark does not depend on CLR-name conventions.</summary>
    internal static void Configure(
        ModelBuilder builder
    )
    {
        var node = builder.Entity<Node>();
        node.HasKey(value => value.NodeId);
        node
            .Property(value => value.NodeId)
            .ValueGeneratedNever();

        node.HasNestedSet(mapping => mapping
            .HasNodeKey(value => value.NodeId)
            .HasBounds(value => value.Start, value => value.End)
            .HasDepth(value => value.Depth)
            .HasTreeId(value => value.TreeId)
            .HasScope(value => value.Tree)
            .HasParent(value => value.Parent)
            .HasPosition(value => value.Position));
    }

    /// <summary>Owns only the custom-bound hierarchy's real model and provider services.</summary>
    internal sealed class Context : TrackingMeasurementContext<Context>
    {
        /// <inheritdoc />
        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        ) => Configure(modelBuilder);
    }

    /// <summary>Retains the same nine scalar roles and payload as the original wide-plan and guard workload.</summary>
    internal sealed class Node
    {
        /// <summary>Gets or initializes the assigned node identity.</summary>
        public int NodeId { get; init; }

        /// <summary>Gets or initializes the isolated scope.</summary>
        public int Tree { get; init; }

        /// <summary>Gets or initializes the stable tree identity.</summary>
        public Guid TreeId { get; init; }

        /// <summary>Gets or initializes ordinary application payload.</summary>
        public string? Payload { get; init; }

        /// <summary>Gets or initializes the lower interval endpoint.</summary>
        public long Start { get; init; }

        /// <summary>Gets or initializes the upper interval endpoint.</summary>
        public long End { get; init; }

        /// <summary>Gets or initializes the direct parent identity.</summary>
        public int? Parent { get; init; }

        /// <summary>Gets or initializes zero-based depth.</summary>
        public int Depth { get; init; }

        /// <summary>Gets or initializes sibling position.</summary>
        public long Position { get; init; }
    }
}

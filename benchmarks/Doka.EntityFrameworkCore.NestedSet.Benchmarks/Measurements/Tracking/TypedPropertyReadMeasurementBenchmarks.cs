using Doka.EntityFrameworkCore.NestedSet.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Doka.EntityFrameworkCore.NestedSet.Benchmarks;

/// <summary>
/// Observes live typed parent and structural reads through the exact nullable/converted property model.
/// </summary>

// WHY: BenchmarkDotNet rejects sealed benchmark classes, so this IDisposable keeps the virtual dispose pattern.
// ReSharper disable once ClassWithVirtualMembersNeverInherited.Global
public class TypedPropertyReadMeasurementBenchmarks : IDisposable
{
    private ReadContext _context = null!;
    private ReadProperties _properties = null!;
    private PropertyValues _values = null!;

    /// <summary>Releases owned fixture resources independently of semantic verification.</summary>
    public void Dispose()
    {
        try
        {
            Dispose(disposing: true);
        }
        finally
        {
            GC.SuppressFinalize(this);
        }
    }

    /// <summary>Releases managed fixture resources once, including failed or incomplete setup.</summary>
    /// <param name="disposing">Whether this call owns managed-resource cleanup.</param>
    protected virtual void Dispose(
        bool disposing
    )
    {
        if (!disposing)
        {
            return;
        }

        var context = _context;
        _context = null!;

        // WHY: Dispose also runs after a failed or skipped GlobalSetup, before its field is assigned.
        // ReSharper disable once ConditionalAccessQualifierIsNonNullableAccordingToAPIContract
        context?.Dispose();
    }

    /// <summary>Prepares live property values and resolved metadata independently of measured reads.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _context = new ReadContext();
        var entry = _context.Attach(
            new ReadNode
            {
                Id = 1,
                IntegerParent = 0,
                StructParent = new ValueKey(0),
                Left = 1,
                Right = 2,
                Depth = 3,
                Position = 4,
            });

        _values = entry.CurrentValues;
        _properties = new ReadProperties(entry.Metadata);
        VerifyWorkload();
    }

    /// <summary>Reads every original measured role once through the production typed readers.</summary>
    /// <returns>The independently expected aggregate of parent presence and structural values.</returns>
    [Benchmark]
    public long ReadRoles()
    {
        var integer = NestedSetParent<int>.Read(_values, _properties.IntegerParent);
        var converted = NestedSetParent<ValueKey>.Read(_values, _properties.StructParent);
        var sum = integer.HasValue && converted.HasValue
            ? 1L
            : 0L;

        sum += NestedSetTypedValue<long>.Read(_values, _properties.Left);
        sum += NestedSetTypedValue<long>.Read(_values, _properties.Right);
        sum += NestedSetTypedValue<int>.Read(_values, _properties.Depth);
        sum += NestedSetTypedValue<long>.Read(_values, _properties.Position);

        return sum;
    }

    /// <summary>Checks exact live values without accepting or rejecting measured allocation counts.</summary>
    public void VerifyWorkload()
    {
        if (ReadRoles() != 11
            || _context.ChangeTracker.AutoDetectChangesEnabled)
        {
            throw new InvalidOperationException("The typed property-read workload changed.");
        }
    }

    /// <summary>Verifies the final result and releases the disconnected model owner.</summary>
    [GlobalCleanup]
    public void Cleanup()
    {
        try
        {
            VerifyWorkload();
        }
        finally
        {
            Dispose();
        }
    }

    /// <summary>Retains only the mapped metadata reused by the allocation measurement.</summary>
    private sealed class ReadProperties
    {
        /// <summary>Initializes the benchmark fixture with its explicit dependencies.</summary>
        public ReadProperties(
            IEntityType entityType
        )
        {
            IntegerParent = entityType.FindProperty(nameof(ReadNode.IntegerParent))!;
            StructParent = entityType.FindProperty(nameof(ReadNode.StructParent))!;
            Left = entityType.FindProperty(nameof(ReadNode.Left))!;
            Right = entityType.FindProperty(nameof(ReadNode.Right))!;
            Depth = entityType.FindProperty(nameof(ReadNode.Depth))!;
            Position = entityType.FindProperty(nameof(ReadNode.Position))!;
        }

        /// <summary>Gets the optional integer parent metadata.</summary>
        internal IProperty IntegerParent { get; }

        /// <summary>Gets the optional converted value parent metadata.</summary>
        internal IProperty StructParent { get; }

        /// <summary>Gets the left boundary metadata.</summary>
        internal IProperty Left { get; }

        /// <summary>Gets the right boundary metadata.</summary>
        internal IProperty Right { get; }

        /// <summary>Gets the depth metadata.</summary>
        internal IProperty Depth { get; }

        /// <summary>Gets the sibling position metadata.</summary>
        internal IProperty Position { get; }
    }

    /// <summary>Provides scalar properties, named indexers and generated keys without hierarchy scaffolding.</summary>
    private sealed class ReadContext : TrackingMeasurementContext<ReadContext>
    {
        /// <summary>Names the optional shadow parent.</summary>
        private const string ShadowParent = "ShadowParent";

        /// <summary>Names the dictionary entity mapping.</summary>
        private const string SharedEntity = "TypedPropertyReadShared";

        /// <summary>Names the required dictionary key.</summary>
        private const string SharedKey = "Id";

        /// <summary>Names the optional dictionary parent.</summary>
        private const string SharedParent = "ParentId";

        /// <summary>Creates a model-only context with automatic detection disabled for explicit live reads.</summary>
        internal ReadContext()
        {
            ChangeTracker.AutoDetectChangesEnabled = false;
        }

        /// <inheritdoc />
        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        )
        {
            var node = modelBuilder.Entity<ReadNode>();
            node
                .Property(value => value.Id)
                .ValueGeneratedNever();

            node.Property<int?>(ShadowParent);

            var valueConverter = new ValueConverter<ValueKey, long>(value => value.Value, value => new ValueKey(value));

            var referenceConverter = new ValueConverter<ReferenceKey?, string?>(
                value => ToProvider(value),
                value => FromProvider(value));

            node
                .Property(value => value.StructParent)
                .HasConversion(valueConverter);

            node
                .Property(value => value.ConvertedReferenceParent)
                .HasConversion(referenceConverter);

            var nullable = modelBuilder.Entity<NullableKeyNode>();
            nullable.HasKey(value => value.Id);
            nullable
                .Property(value => value.Id)
                .IsRequired()
                .ValueGeneratedNever();

            modelBuilder.Entity<TemporaryKeyNode>();

            var shared = modelBuilder.SharedTypeEntity<Dictionary<string, object?>>(SharedEntity);
            shared
                .IndexerProperty<int>(SharedKey)
                .ValueGeneratedNever();

            shared.IndexerProperty<int?>(SharedParent);
            shared.HasKey(SharedKey);
        }

        /// <summary>Converts optional reference storage without invoking its misleading domain operators.</summary>
        private static string? ToProvider(
            ReferenceKey? value
        ) => value?.Value;

        /// <summary>Restores optional provider storage without replacing a missing parent with a default key.</summary>
        private static ReferenceKey? FromProvider(
            string? value
        ) => value is null
            ? null
            : new ReferenceKey(value);
    }

    /// <summary>Provides an operator-free converted value key.</summary>
    private readonly struct ValueKey : IEquatable<ValueKey>
    {
        /// <summary>Initializes the benchmark fixture with its explicit dependencies.</summary>
        public ValueKey(
            long value
        )
        {
            Value = value;
        }

        /// <summary>Gets the stored scalar identity.</summary>
        public long Value { get; }

        /// <inheritdoc />
        public bool Equals(
            ValueKey other
        ) => Value == other.Value;

        /// <inheritdoc />
        public override bool Equals(
            object? obj
        ) => obj is ValueKey other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => Value.GetHashCode();
    }

    /// <summary>Exposes misleading domain operators to exercise reference identity checks for null.</summary>
    private sealed class ReferenceKey : IEquatable<ReferenceKey>
    {
        /// <summary>Initializes the benchmark fixture with its explicit dependencies.</summary>
        public ReferenceKey(
            string value
        )
        {
            Value = value;
        }

        /// <summary>Gets the stored reference identity.</summary>
        public string Value { get; }

        /// <inheritdoc />
        public bool Equals(
            ReferenceKey? other
        ) => other is not null && Value == other.Value;

        /// <inheritdoc />
        public override bool Equals(
            object? obj
        ) => obj is ReferenceKey other && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Value);

        // WHY: Both domain operators deliberately ignore their operands; the reads must not invoke them.
        // ReSharper disable UnusedParameter.Local
        /// <summary>Deliberately reports every pair equal; presence must not invoke this domain operator.</summary>
        public static bool operator ==(
            ReferenceKey? first,
            ReferenceKey? second
        ) => true;

        /// <summary>Deliberately hides all inequality; parent presence must ignore this domain operator.</summary>
        public static bool operator !=(
            ReferenceKey? first,
            ReferenceKey? second
        ) => false;

        // ReSharper restore UnusedParameter.Local
    }

    /// <summary>Exposes ordinary structural values and all supported optional parent shapes.</summary>
    private sealed class ReadNode
    {
        /// <summary>Gets or initializes the assigned row identity.</summary>
        public int Id { get; init; }

        /// <summary>Gets or initializes the optional integer parent.</summary>
        public int? IntegerParent { get; init; }

        /// <summary>Gets or initializes the optional Guid parent.</summary>
        public Guid? GuidParent { get; init; }

        /// <summary>Gets or initializes the optional string parent.</summary>
        public string? ReferenceParent { get; init; }

        /// <summary>Gets or initializes the optional converted reference parent.</summary>
        public ReferenceKey? ConvertedReferenceParent { get; init; }

        /// <summary>Gets or initializes the optional operator-free value parent.</summary>
        public ValueKey? StructParent { get; init; }

        /// <summary>Gets or initializes the left boundary.</summary>
        public long Left { get; init; }

        /// <summary>Gets or initializes the right boundary.</summary>
        public long Right { get; init; }

        /// <summary>Gets or initializes the depth.</summary>
        public int Depth { get; init; }

        /// <summary>Gets or initializes the sibling position.</summary>
        public long Position { get; init; }
    }

    /// <summary>Retains EF's supported required key with nullable CLR storage.</summary>
    private sealed class NullableKeyNode
    {
        /// <summary>Gets or initializes the required identity with nullable CLR storage.</summary>
        public int? Id { get; init; }

        /// <summary>Gets or initializes the optional parent using the same CLR storage shape.</summary>
        public int? ParentId { get; init; }
    }

    /// <summary>Uses conventional temporary integer key generation.</summary>
    private sealed class TemporaryKeyNode
    {
        /// <summary>Gets or initializes the generated row identity.</summary>
        public int Id { get; init; }
    }
}

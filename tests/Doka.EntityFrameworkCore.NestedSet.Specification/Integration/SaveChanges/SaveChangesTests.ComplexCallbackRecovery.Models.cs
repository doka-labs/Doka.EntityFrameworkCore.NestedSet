namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SaveChangesTests
{
    /// <summary>Combines the hierarchy with an ordinary, independently versioned complex payload row.</summary>
    private sealed class ComplexCallbackContext : NestedSetDbContext
    {
        /// <summary>Uses the configured model and database connection.</summary>
        /// <param name="options">The exact Entity Framework options supplied by the fixture.</param>
        public ComplexCallbackContext(
            DbContextOptions options
        ) : base(options) { }

        /// <inheritdoc />
        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        )
        {
            ConfigureNavigationModel(modelBuilder);
            var row = modelBuilder.Entity<ComplexCallbackRow>();
            row.ToTable("ComplexCallbackRows");
            row
                .Property(value => value.Id)
                .ValueGeneratedNever();

            row
                .Property(value => value.Label)
                .HasMaxLength(128);

            row
                .Property(value => value.Version)
                .IsConcurrencyToken();

            row.ComplexCollection(
                value => value.Items,
                items =>
                {
                    items.ToJson("Items");
                    items.IsRequired(false);
                    items
                        .Property(value => value.Text)
                        .IsRequired();

                    items.ComplexCollection(
                        value => value.Parts,
                        parts =>
                        {
                            parts.IsRequired(false);
                            parts
                                .Property(value => value.Text)
                                .IsRequired();
                        });
                });

            row.ComplexProperty(
                value => value.Address,
                address =>
                {
                    address.ToJson("Address");
                    address.IsRequired(false);
                    address
                        .Property(value => value.Text)
                        .IsRequired();

                    address.ComplexCollection(
                        value => value.Tags,
                        tags =>
                        {
                            tags.IsRequired(false);
                            tags
                                .Property(value => value.Text)
                                .IsRequired();
                        });
                });
        }
    }

    /// <summary>Contains ordinary application data without table sharing or hierarchy-owned properties.</summary>
    private sealed class ComplexCallbackRow
    {
        /// <summary>Gets or initializes the assigned application identity.</summary>
        public int Id { get; init; }

        /// <summary>
        /// Gets or initializes explicit ordinary payload used by managed callbacks and concurrency tests.
        /// </summary>
        public string Label { get; init; } = "original row";

        /// <summary>Gets or initializes the independent application-managed concurrency token.</summary>
        public int Version { get; init; } = 7;

        /// <summary>Gets or sets an optional JSON complex collection with nested collections.</summary>
        public List<ComplexCallbackItem>? Items { get; set; } = [];

        /// <summary>Gets or sets an optional JSON complex reference containing another complex collection.</summary>
        public ComplexCallbackAddress? Address { get; set; }
    }

    /// <summary>Provides a reference collection element with independently mutable nested complex values.</summary>
    private sealed class ComplexCallbackItem
    {
        /// <summary>Gets or sets the element's ordinary scalar payload.</summary>
        public string Text { get; set; } = string.Empty;

        /// <summary>Gets or sets an optional nested complex collection.</summary>
        public List<ComplexCallbackLeaf>? Parts { get; set; } = [];
    }

    /// <summary>Provides an optional complex reference and its nested collection.</summary>
    private sealed class ComplexCallbackAddress
    {
        /// <summary>Gets or initializes the required presence leaf.</summary>
        public string Text { get; init; } = string.Empty;

        /// <summary>Gets or initializes optional nested complex collection values.</summary>
        public List<ComplexCallbackLeaf>? Tags { get; init; } = [];
    }

    /// <summary>Provides a nested reference element whose identity and scalar state must survive recovery.</summary>
    private sealed class ComplexCallbackLeaf
    {
        /// <summary>Gets or initializes the nested element's ordinary scalar payload.</summary>
        public string Text { get; init; } = string.Empty;
    }
}

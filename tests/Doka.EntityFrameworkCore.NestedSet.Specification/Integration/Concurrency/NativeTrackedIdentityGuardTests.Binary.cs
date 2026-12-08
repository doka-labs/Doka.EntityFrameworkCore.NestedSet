namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Keeps binary NodeKeys on the native scalar fallback without assuming CLR database equality.</summary>
public abstract partial class NativeTrackedIdentityGuardTests
{
    /// <summary>Binary NodeKeys fit one fixed-parameter membership probe beyond the former 64-key limit.</summary>
    [Fact]
    public async Task DeleteTreeAsync_BinaryKeys_UseOneNativeProbeForSixtyFiveCandidates()
    {
        // Arrange
        var probe = new NativeGuardProbe();
        await using var context = await _fixture.CreateContextAsync<BinaryGuardContext>(
            Engine,
            static options => new BinaryGuardContext(options),
            cancellationToken: TestContext.Current.CancellationToken,
            probe);

        var root = NativeTrackedIdentityGuardTestSupport.NextRoot(1000);
        var affectedTree = Guid.NewGuid();
        var otherTree = Guid.NewGuid();
        await SeedBinaryTreeAsync(
            context,
            affectedTree,
            root,
            1,
            cancellationToken: TestContext.Current.CancellationToken);

        await SeedBinaryTreeAsync(
            context,
            otherTree,
            root + 100,
            64,
            cancellationToken: TestContext.Current.CancellationToken);

        var tracked = await context
            .Set<BinaryGuardNode>()
            .Where(node => node.TreeId == otherTree)
            .ToArrayAsync(CancellationToken.None);

        probe.Armed = true;

        // Act
        var failure = await Record.ExceptionAsync(() => context
            .NestedSet<BinaryGuardNode>()
            .DeleteTreeAsync(affectedTree, CancellationToken.None));

        // Assert
        Assert.Null(failure);
        Assert.Equal(65, tracked.Length);
        Assert.Equal(1, probe.NativeReads);

        // WHY: EF10 pads a 65-element fixed IN collection to 70 key parameters, plus one TreeId parameter.
        Assert.Equal(71, probe.MaximumNativeParameters);
        Assert.All(
            tracked,
            node => Assert.Equal(
                EntityState.Unchanged,
                context.Entry(node)
                    .State));
    }

    /// <summary>Imports fixed-width distinct binary keys without provider-dependent padding aliases.</summary>
    /// <param name="context">The context that runs the database work.</param>
    /// <param name="treeId">The stable identity of the tree.</param>
    /// <param name="root">The key of the root; children use the following keys.</param>
    /// <param name="children">The number of children below the root.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    private static async Task SeedBinaryTreeAsync(
        DbContext context,
        Guid treeId,
        int root,
        int children,
        CancellationToken cancellationToken
    )
    {
        var branches = Enumerable
            .Range(0, children)
            .Select(index => new NestedSetBranch<BinaryGuardNode>(
                new BinaryGuardNode
                {
                    Id = BitConverter.GetBytes(root + index + 1),
                    Name = $"Child-{index:D3}",
                }))
            .ToArray();

        var branch = new NestedSetBranch<BinaryGuardNode>(
            new BinaryGuardNode
            {
                Id = BitConverter.GetBytes(root),
                Name = "Root",
            },
            branches);

        await context
            .NestedSet<BinaryGuardNode>()
            .InsertForestAsync([new NestedSetTreeImport<BinaryGuardNode, Guid>(treeId, branch)], cancellationToken);

        context.ChangeTracker.Clear();
    }

    /// <summary>Maps binary key and parent columns with identical fixed maximum widths.</summary>
    private sealed class BinaryGuardContext : DbContext
    {
        /// <summary>Uses the configured model and database connection.</summary>
        /// <param name="options">The exact Entity Framework options supplied by the fixture.</param>
        public BinaryGuardContext(
            DbContextOptions<BinaryGuardContext> options
        ) : base(options) { }

        /// <inheritdoc />
        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        )
        {
            var node = modelBuilder.Entity<BinaryGuardNode>();
            node.ToTable("BinaryGuardNodes");
            node.HasKey(value => value.Id);
            node
                .Property(value => value.Id)
                .HasMaxLength(sizeof(int))
                .ValueGeneratedNever();

            node
                .Property(value => value.ParentId)
                .HasMaxLength(sizeof(int));

            node
                .Property(value => value.Name)
                .HasMaxLength(100);

            node
                .HasOne<BinaryGuardNode>()
                .WithMany()
                .HasForeignKey(value => value.ParentId)
                .OnDelete(DeleteBehavior.Restrict);

            node.HasNestedSet(nestedSet => nestedSet
                .HasNodeKey(value => value.Id)
                .HasTreeId(value => value.TreeId)
                .HasParent(value => value.ParentId)
                .HasBounds(value => value.Left, value => value.Right)
                .HasDepth(value => value.Depth)
                .HasPosition(value => value.Position));
        }
    }

    /// <summary>Provides mutable binary keys while retaining required typed geometry and tree identity.</summary>
    private sealed class BinaryGuardNode
    {
        /// <summary>Gets or initializes the binary node key.</summary>
        public byte[] Id { get; init; } = [];

        /// <summary>Gets or initializes the stable tree identity.</summary>
        public Guid TreeId { get; init; }

        /// <summary>Gets or initializes the optional binary parent key.</summary>
        public byte[]? ParentId { get; init; }

        /// <summary>Gets or initializes the left traversal bound.</summary>
        public long Left { get; init; }

        /// <summary>Gets or initializes the right traversal bound.</summary>
        public long Right { get; init; }

        /// <summary>Gets or initializes the root-relative depth.</summary>
        public int Depth { get; init; }

        /// <summary>Gets or initializes the sibling position.</summary>
        public long Position { get; init; }

        /// <summary>Gets or initializes the ordinary application payload.</summary>
        public string Name { get; init; } = string.Empty;
    }
}

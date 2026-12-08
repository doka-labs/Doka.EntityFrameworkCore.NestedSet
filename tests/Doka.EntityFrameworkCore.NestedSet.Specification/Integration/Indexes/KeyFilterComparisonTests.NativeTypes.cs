namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class KeyFilterComparisonTests
{
    /// <summary>Gets engine-neutral native key and bounded batch cases.</summary>
    public static IEnumerable<ITheoryDataRow> NativeScalarCases
    {
        get
        {
            foreach (var key in new[]
                {
                    "Int64",
                    "Int16",
                    "Byte",
                    "Boolean",
                    "Decimal",
                    "Single",
                    "Double",
                    "DateTime",
                    "DateTimeOffset",
                    "DateOnly",
                    "TimeOnly",
                    "TimeSpan",
                })
            {
                foreach (var count in new[] { 0, 1, 2, 64 })
                {
                    // WHY: Doka converts DateTimeOffset; this case promises an unconverted native key mapping.
                    yield return key == "DateTimeOffset"
                        ? new EngineTheoryDataRow(
                            [key, count],
                            ["MySql", "MariaDb"],
                            "Doka converts DateTimeOffset, outside this unconverted native-key mapping contract.")
                        : new TheoryDataRow<string, int>(key, count);
                }
            }
        }
    }

    /// <summary>Compares one native key type and batch shape after its isolated rows have been arranged.</summary>
    [EngineTheory]
    [EngineMemberData(nameof(NativeScalarCases))]
    public Task CompareNativeAsync_NativeScalarTypes_PreserveCollectionEqualityAtEveryBatchSize(
        string key,
        int count
    ) => key switch
    {
        "Int64" => CompareNativeAsync(
            Engine,
            count,
            index => (long)int.MaxValue + index,
            cancellationToken: TestContext.Current.CancellationToken),
        "Int16" => CompareNativeAsync(
            Engine,
            count,
            index => (short)index,
            cancellationToken: TestContext.Current.CancellationToken),
        "Byte" => CompareNativeAsync(
            Engine,
            count,
            index => (byte)index,
            cancellationToken: TestContext.Current.CancellationToken),
        "Boolean" => CompareNativeAsync(
            Engine,
            count,
            index => index % 2 == 0,
            cancellationToken: TestContext.Current.CancellationToken),
        "Decimal" => CompareNativeAsync(
            Engine,
            count,
            index => index / 10m,
            cancellationToken: TestContext.Current.CancellationToken),
        "Single" => CompareNativeAsync(
            Engine,
            count,
            index => index / 4f,
            cancellationToken: TestContext.Current.CancellationToken),
        "Double" => CompareNativeAsync(
            Engine,
            count,
            index => index / 4d,
            cancellationToken: TestContext.Current.CancellationToken),
        "DateTime" => CompareNativeAsync(
            Engine,
            count,
            index => DateTime.UnixEpoch.AddDays(index),
            cancellationToken: TestContext.Current.CancellationToken),
        "DateTimeOffset" => CompareNativeAsync(
            Engine,
            count,
            index => DateTimeOffset.UnixEpoch.AddDays(index),
            cancellationToken: TestContext.Current.CancellationToken),
        "DateOnly" => CompareNativeAsync(
            Engine,
            count,
            index => DateOnly.FromDayNumber(730000 + index),
            cancellationToken: TestContext.Current.CancellationToken),
        "TimeOnly" => CompareNativeAsync(
            Engine,
            count,
            index => TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(index)),
            cancellationToken: TestContext.Current.CancellationToken),
        "TimeSpan" => CompareNativeAsync(
            Engine,
            count,
            index => TimeSpan.FromMinutes(index),
            cancellationToken: TestContext.Current.CancellationToken),
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };

    /// <summary>
    /// Runs exactly one arrange, comparison, and assertion sequence for a discovered native key case.
    /// </summary>
    /// <param name="engine">The real database engine used by the case.</param>
    /// <param name="count">The number of keys in the filter.</param>
    /// <param name="createKey">Creates the key for a seeded row number.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    private async Task CompareNativeAsync<TKey>(
        string engine,
        int count,
        Func<int, TKey> createKey,
        CancellationToken cancellationToken
    )
        where TKey : struct
    {
        // Arrange
        var database = await _fixture.ResetAsync(engine, cancellationToken: cancellationToken);
        await using var source = database.CreateContext();
        var options = new DbContextOptionsBuilder().ConfigureTestWarnings();
        var connection = source.Database.GetConnectionString()!;

        switch (engine)
        {
            case "Sqlite":
                options.UseSqlite(
                    connection,
                    provider => provider
                        .CommandTimeout(0)
                        .UseNestedSets());

                break;
            case "PostgreSql":
                options.UseNpgsql(
                    connection,
                    provider => provider
                        .CommandTimeout(0)
                        .UseNestedSets());

                break;
            case "SqlServer":
                options.UseSqlServer(
                    connection,
                    provider => provider
                        .CommandTimeout(0)
                        .UseNestedSets());

                break;
            default:
                options.UseMySql(
                    connection,
                    engine == "MariaDb"
                        ? DatabaseTestTargets.MariaDb
                        : DatabaseTestTargets.MySql,
                    provider => provider.UseNestedSets());

                break;
        }

        var probe = new EnterpriseProbe(captureParameterBindings: true);
        options.AddInterceptors(probe);
        await using var context = new NativeKeyContext<TKey>(options.Options);
        FunctionalTestContextPolicy.Configure(context);

        // WHY: The comparison must exercise mappings accepted by the library, not only EF-mappable CLR values.
        _ = NestedSetMapping<NativeKeyNode<TKey>, TKey, int>.For(
            context,
            context.Model.FindEntityType(typeof(NativeKeyNode<TKey>))!);

        Exception? comparisonFailure = null;

        try
        {
            await context
                .GetService<IRelationalDatabaseCreator>()
                .CreateTablesAsync(cancellationToken);

            var values = Enumerable
                .Range(0, 256)
                .Select(createKey)
                .Distinct()
                .ToArray();

            // WHY: The source ordinal also defines independent nested-set bounds and sibling positions.
            // ReSharper disable once ForCanBeConvertedToForeach
            // ReSharper disable once LoopCanBeConvertedToQuery
            for (var index = 0; index < values.Length; index++)
            {
                await context.AddAsync(
                    new NativeKeyNode<TKey>
                    {
                        Id = values[index],
                        Scope = 1,
                        Left = index * 2 + 1,
                        Right = index * 2 + 2,
                        Position = index,
                    },
                    cancellationToken);
            }

            await context.SavePrecomputedHierarchyAsync(cancellationToken);
            await QueryPlanTestSupport.RefreshStatisticsAsync<NativeKeyNode<TKey>>(
                context,
                engine,
                cancellationToken: cancellationToken);

            context.ChangeTracker.Clear();
            var evidence = new List<string>();
            var keys = values
                .Take(count)
                .ToArray();

            // Act
            var (equality, contains, production) = await CompareAsync<NativeKeyNode<TKey>, TKey>(
                context,
                probe,
                engine,
                nameof(NativeKeyNode<>.Id),
                keys,
                evidence,
                cancellationToken: cancellationToken);

            await QueryPlanTestSupport.WriteEvidenceAsync(
                $"{engine}-native-key-filter-{typeof(TKey).Name}-{count}",
                evidence,
                cancellationToken: cancellationToken);

            // Assert
            Assert.Equal(keys.Length, equality.Length);
            Assert.Equal(equality, contains);
            Assert.Equal(equality, production);
        }
        catch (Exception failure)
        {
            comparisonFailure = failure;

            throw;
        }
        finally
        {
            // WHY: Cases reuse a fixture database but own these two model tables; cleanup makes discovery order
            // irrelevant. Its protected completion retains both comparison and independent DROP failures.
            await QueryPlanTestSupport.DropOwnedTablesAsync(context, comparisonFailure);
        }
    }

    /// <summary>Maps a native scalar key without converters or provider-independent ordering assumptions.</summary>
    private sealed class NativeKeyContext<TKey> : DbContext
        where TKey : struct
    {
        /// <summary>Uses the fixture engine while retaining a distinct EF model for this CLR key type.</summary>
        internal NativeKeyContext(
            DbContextOptions options
        ) : base(options) { }

        /// <inheritdoc />
        protected override void OnModelCreating(
            ModelBuilder modelBuilder
        )
        {
            var name = "KeyFilter_" + typeof(TKey).Name;
            var node = modelBuilder.Entity<NativeKeyNode<TKey>>();

            node.ToTable(name);
            node
                .Property(entity => entity.Id)
                .ValueGeneratedNever();

            node.HasNestedSet(builder => builder
                .HasTreeId(entity => entity.TreeId)
                .HasScope(entity => entity.Scope)
                .HasParent(entity => entity.ParentId));
        }
    }

    /// <summary>
    /// Provides actual native key and nullable-parent properties for collection translation comparisons.
    /// </summary>
    private sealed class NativeKeyNode<TKey> : IScopedNestedSetNode<TKey, Guid, int>
        where TKey : struct
    {
        /// <summary>Gets or initializes the optional native parent key.</summary>
        public TKey? ParentId { get; init; }

        /// <summary>Gets or initializes the stable tree identity.</summary>
        public Guid TreeId { get; init; }

        /// <inheritdoc />
        public TKey Id { get; init; }

        /// <summary>Gets or initializes the isolated forest.</summary>
        public int Scope { get; init; }

        /// <inheritdoc />
        public long Left { get; init; }

        /// <inheritdoc />
        public long Right { get; init; }

        /// <inheritdoc />
        public int Depth { get; init; }

        /// <inheritdoc />
        public long Position { get; init; }
    }
}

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
    /// <param name="key">The native CLR key type of the isolated table.</param>
    /// <param name="count">The number of keys in the filter.</param>
    [EngineTheory]
    [EngineMemberData(nameof(NativeScalarCases))]
    public async Task Matches_NativeScalarKeys_PreserveCollectionEqualityAtEveryBatchSize(
        string key,
        int count
    )
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var source = database.CreateContext();
        var probe = new EnterpriseProbe(captureParameterBindings: true);
        var table = ArrangeNativeKeyTable(key, NativeKeyOptions(Engine, source.Database.GetConnectionString()!, probe));
        await using var context = table.Context;
        Exception? comparisonFailure = null;

        try
        {
            var (compare, keyCount) = await table.SeedAsync(
                Engine,
                count,
                cancellationToken: TestContext.Current.CancellationToken);

            var evidence = new List<string>();

            // Act
            var (equality, contains, production) = await compare(
                context,
                probe,
                Engine,
                evidence,
                TestContext.Current.CancellationToken);

            await QueryPlanTestSupport.WriteEvidenceAsync(
                $"{Engine}-native-key-filter-{table.KeyTypeName}-{count}",
                evidence,
                cancellationToken: TestContext.Current.CancellationToken);

            // Assert
            Assert.Equal(keyCount, equality.Length);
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

    /// <summary>Selects the isolated native-key table of one CLR key type and its distinct value sequence.</summary>
    /// <param name="key">The native CLR key type of the isolated table.</param>
    /// <param name="options">The fixture engine options of the table's context.</param>
    /// <returns>The table whose context owns the model tables of this key type.</returns>
    private static NativeKeyTable ArrangeNativeKeyTable(
        string key,
        DbContextOptions options
    ) => key switch
    {
        "Int64" => new NativeKeyTable<long>(options, static index => (long)int.MaxValue + index),
        "Int16" => new NativeKeyTable<short>(options, static index => (short)index),
        "Byte" => new NativeKeyTable<byte>(options, static index => (byte)index),
        "Boolean" => new NativeKeyTable<bool>(options, static index => index % 2 == 0),
        "Decimal" => new NativeKeyTable<decimal>(options, static index => index / 10m),
        "Single" => new NativeKeyTable<float>(options, static index => index / 4f),
        "Double" => new NativeKeyTable<double>(options, static index => index / 4d),
        "DateTime" => new NativeKeyTable<DateTime>(options, static index => DateTime.UnixEpoch.AddDays(index)),
        "DateTimeOffset" => new NativeKeyTable<DateTimeOffset>(
            options,
            static index => DateTimeOffset.UnixEpoch.AddDays(index)),
        "DateOnly" => new NativeKeyTable<DateOnly>(options, static index => DateOnly.FromDayNumber(730000 + index)),
        "TimeOnly" => new NativeKeyTable<TimeOnly>(
            options,
            static index => TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(index))),
        "TimeSpan" => new NativeKeyTable<TimeSpan>(options, static index => TimeSpan.FromMinutes(index)),
        _ => throw new ArgumentOutOfRangeException(nameof(key)),
    };

    /// <summary>Configures the fixture engine without a command timeout and with the probe as interceptor.</summary>
    /// <param name="engine">The real database engine used by the case.</param>
    /// <param name="connection">The connection string of the fixture database.</param>
    /// <param name="probe">Captures the executed commands.</param>
    /// <returns>The options of the native-key context.</returns>
    private static DbContextOptions NativeKeyOptions(
        string engine,
        string connection,
        EnterpriseProbe probe
    )
    {
        var options = new DbContextOptionsBuilder().ConfigureTestWarnings();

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
                        .SetPostgresVersion(DatabaseTestTargets.PostgreSql)
                        .CommandTimeout(0)
                        .UseNestedSets());

                break;
            case "SqlServer":
                options.UseSqlServer(
                    connection,
                    provider => provider
                        .UseCompatibilityLevel(DatabaseTestTargets.SqlServerCompatibilityLevel)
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

        options.AddInterceptors(probe);

        return options.Options;
    }

    /// <summary>Owns the context of one isolated native-key table and arranges its rows.</summary>
    private abstract class NativeKeyTable
    {
        /// <summary>Retains the context that owns the model tables of this key type.</summary>
        /// <param name="context">The context of the native-key model.</param>
        protected NativeKeyTable(
            DbContext context
        )
        {
            Context = context;
        }

        /// <summary>Gets the context that owns the model tables of this key type.</summary>
        internal DbContext Context { get; }

        /// <summary>Gets the CLR name of the native key type.</summary>
        internal abstract string KeyTypeName { get; }

        /// <summary>
        /// Creates the tables, inserts the distinct native values and refreshes the statistics.
        /// </summary>
        /// <param name="engine">The real database engine used by the case.</param>
        /// <param name="count">The requested number of keys in the filter.</param>
        /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
        /// <returns>The comparison over the first distinct keys and the number of those keys.</returns>
        internal abstract Task<(KeyComparison Compare, int KeyCount)> SeedAsync(
            string engine,
            int count,
            CancellationToken cancellationToken
        );
    }

    /// <summary>Owns the context of the isolated table of one native CLR key type.</summary>
    /// <typeparam name="TKey">The native CLR key type.</typeparam>
    private sealed class NativeKeyTable<TKey> : NativeKeyTable
        where TKey : struct
    {
        private readonly Func<int, TKey> _createKey;

        /// <summary>Creates the native-key context under the functional test policy.</summary>
        /// <param name="options">The fixture engine options of the context.</param>
        /// <param name="createKey">Creates the key for a seeded row number.</param>
        internal NativeKeyTable(
            DbContextOptions options,
            Func<int, TKey> createKey
        ) : base(CreateContext(options))
        {
            _createKey = createKey;
        }

        /// <inheritdoc />
        internal override string KeyTypeName => typeof(TKey).Name;

        /// <inheritdoc />
        internal override async Task<(KeyComparison Compare, int KeyCount)> SeedAsync(
            string engine,
            int count,
            CancellationToken cancellationToken
        )
        {
            // WHY: The comparison must exercise mappings accepted by the library, not only EF-mappable CLR values.
            _ = NestedSetMapping<NativeKeyNode<TKey>, TKey, int>.For(
                Context,
                Context.Model.FindEntityType(typeof(NativeKeyNode<TKey>))!);

            await Context
                .GetService<IRelationalDatabaseCreator>()
                .CreateTablesAsync(cancellationToken);

            var values = Enumerable
                .Range(0, 256)
                .Select(_createKey)
                .Distinct()
                .ToArray();

            // WHY: The source ordinal also defines independent nested-set bounds and sibling positions.
            // ReSharper disable once ForCanBeConvertedToForeach
            // ReSharper disable once LoopCanBeConvertedToQuery
            for (var index = 0; index < values.Length; index++)
            {
                await Context.AddAsync(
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

            await Context.SavePrecomputedHierarchyAsync(cancellationToken);
            await QueryPlanTestSupport.RefreshStatisticsAsync<NativeKeyNode<TKey>>(
                Context,
                engine,
                cancellationToken: cancellationToken);

            Context.ChangeTracker.Clear();
            var keys = values
                .Take(count)
                .ToArray();

            return (ArrangeComparison<NativeKeyNode<TKey>, TKey>(nameof(NativeKeyNode<>.Id), keys), keys.Length);
        }

        /// <summary>Creates the native-key context and applies the functional test policy.</summary>
        /// <param name="options">The fixture engine options of the context.</param>
        /// <returns>The configured context.</returns>
        private static NativeKeyContext<TKey> CreateContext(
            DbContextOptions options
        )
        {
            var context = new NativeKeyContext<TKey>(options);
            FunctionalTestContextPolicy.Configure(context);

            return context;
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

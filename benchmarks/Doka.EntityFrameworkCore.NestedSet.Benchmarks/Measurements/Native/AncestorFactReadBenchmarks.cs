namespace Doka.EntityFrameworkCore.NestedSet.Benchmarks;

/// <summary>
/// Observes complete native indexed fact reads, including provider reader and occurrence materialization.
/// </summary>
[Config(typeof(DatabaseBenchmarkConfiguration))]
public partial class AncestorFactReadBenchmarks : IDatabaseBenchmark, IAsyncDisposable
{
    private readonly CommandObservation _observation = new();
    private NativeIndexedContext? _context;
    private IQueryable<NativeFactPair>? _query;
    private NativeFactPair[]? _result;

    /// <summary>Gets or sets an original native indexed read profile.</summary>
    [ParamsSource(nameof(Cases))]

    // WHY: BenchmarkDotNet assigns [Params] values through a public setter; it rejects other accessor forms.
    // ReSharper disable once AutoPropertyCanBeMadeGetOnly.Global
    public NativeFactCase Case { get; set; } = new("Fact", 100_000, false, false, true);

    /// <summary>Gets all fact, union, missing, million-node and consumer membership read profiles.</summary>
    public static IEnumerable<NativeFactCase> Cases => NativeFactCase.All;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        try
        {
            _query = null;
            _result = null;

            if (_context is { } context)
            {
                _context = null;
                await context.DisposeAsync();
            }
        }
        finally
        {
            // WHY: Finalization suppression belongs to the owned lifecycle even when cleanup fails.
            GC.SuppressFinalize(this);
        }
    }

    /// <inheritdoc />
    CommandObservation IDatabaseBenchmark.Observation => _observation;

    /// <summary>Rejects unsupported engines before preparing a native indexed read.</summary>
    [GlobalSetup]
    public void Initialize()
    {
        ArgumentNullException.ThrowIfNull(Case);

        if (BenchmarkRunOptions.Current.Engine is not (BenchmarkEngine.MySql or BenchmarkEngine.MariaDb))
        {
            throw new ArgumentException("Native ancestor fact reads require MySQL or MariaDB.");
        }
    }

    /// <inheritdoc />
    public async Task PrepareAsync(
        CancellationToken cancellationToken
    )
    {
        await CleanupAsync();
        Initialize();
        var builder = new DbContextOptionsBuilder<NativeIndexedContext>();
        BenchmarkEnvironment.ConfigureProvider(
            builder,
            BenchmarkRunOptions.Current.Engine,
            BenchmarkEnvironment.ConnectionString);

        if (BenchmarkRunOptions.Current.Diagnostics)
        {
            builder.AddInterceptors(_observation);
        }

        var context = new NativeIndexedContext(builder.Options);
        _context = context;
        await context.Database.EnsureDeletedAsync(cancellationToken);
        await context.Database.EnsureCreatedAsync(cancellationToken);
        await context.Database.OpenConnectionAsync(cancellationToken);
        await SeedNodesAsync(context, cancellationToken);
        await SeedFactsAsync(context, cancellationToken);
        _query = NativeFactQueries.Build(context, Case, NativeFactQueries.Selected(Case));
        _observation.Reset();
    }

    /// <inheritdoc />
    public Task VerifyAsync(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = _result ?? throw new InvalidOperationException("The indexed fact read was not executed.");
        var expected = Expected()
            .OrderBy(row => row.Occurrence)
            .ThenBy(row => row.Owner)
            .ToArray();

        var actual = result
            .OrderBy(row => row.Occurrence)
            .ThenBy(row => row.Owner)
            .ToArray();

        BenchmarkFixture.Require(
            actual.SequenceEqual(expected),
            "The indexed fact read changed identity, distance or multiplicity.");

        BenchmarkFixture.Require(
            !_context!
                .ChangeTracker
                .Entries()
                .Any(),
            "The scalar indexed read tracked an entity.");

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    [GlobalCleanup]
    public async Task CleanupAsync() => await DisposeAsync();

    /// <summary>Recreates identical physical rows and statistics before each observed read.</summary>
    [IterationSetup]
    public void Prepare() => BenchmarkLifecycle.Complete(PrepareAsync(CancellationToken.None));

    /// <summary>Reads and materializes the complete occurrence bag exactly once.</summary>
    [Benchmark]
    public async Task Read()
    {
        _result = await (_query ?? throw new InvalidOperationException("Prepare the indexed fact query first."))
            .ToArrayAsync(CancellationToken.None);
    }

    /// <summary>Compares every returned occurrence and ancestor against independent adjacency.</summary>
    [IterationCleanup]
    public void Verify() => BenchmarkLifecycle.Complete(VerifyAsync(CancellationToken.None));

    /// <summary>Derives all expected ancestor pairs solely from the star/chain adjacency input.</summary>
    private IEnumerable<NativeFactPair> Expected()
    {
        if (!Case.Matches
            && Case.Operation != "NotAny")
        {
            yield break;
        }

        var selected = NativeFactQueries.Selected(Case);

        // WHY: The source index identifies the two independent occurrence facts used by the original oracle.
        // ReSharper disable once ForCanBeConvertedToForeach
        // ReSharper disable once LoopCanBeConvertedToQuery
        for (var index = 0; index < selected.Length; index++)
        {
            var source = selected[index];
            var owner = Case.Inclusive
                ? source
                : Case.Chain
                    ? source - 1
                    : 1;

            var distance = Case.Inclusive
                ? 0
                : 1;

            while (owner >= 1)
            {
                var include = Case.Operation switch
                {
                    "Any" or "Contains" => Case.Matches && owner is 1 or 20,
                    "NotAny" => !Case.Matches || owner is not (1 or 20),
                    _ => true,
                };

                if (include)
                {
                    yield return new NativeFactPair(index * 4 + 3, source, owner, distance);
                    yield return new NativeFactPair(index * 4 + 4, source, owner, distance);
                }

                if (owner == 1)
                {
                    break;
                }

                owner = Case.Chain
                    ? owner - 1
                    : 1;

                distance++;
            }
        }
    }

    /// <summary>Creates an assigned ordinary application row outside the measured read.</summary>
    private static NativeIndexedFact Fact(
        int id,
        int node,
        string label
    ) => new()
    {
        Scope = NativeFactQueries.Scope,
        Id = id,
        NodeId = node,
        Label = label,
    };
}

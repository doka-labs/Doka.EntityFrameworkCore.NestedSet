namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Observes commands and actual compilation events without adding a provider singleton identity.</summary>
internal sealed class ScaleProbe : DbCommandInterceptor, IObserver<KeyValuePair<string, object?>>, IDisposable
{
    private readonly Dictionary<Guid, ScaleCommand> _readers = [];
    private DbContext? _context;
    private IDisposable? _subscription;

    /// <summary>Gets commands observed within the explicitly reset measurement window.</summary>
    internal List<ScaleCommand> Commands { get; } = [];

    /// <summary>Gets actual query compilations reported by EF for this context.</summary>
    internal int Compilations { get; private set; }

    /// <summary>Gets command offsets at compilation time for attributing post-write refresh queries.</summary>
    internal List<int> CompilationCommandOffsets { get; } = [];

    /// <summary>Gets readers currently open on the observed context's provider connection.</summary>
    internal int ActiveReaders { get; private set; }

    /// <inheritdoc />
    public void Dispose() => _subscription?.Dispose();

    /// <summary>Ignores the completion of the observed sequence.</summary>
    public void OnCompleted() { }

    /// <summary>Rethrows an error reported by the observed sequence.</summary>
    /// <param name="error">The reported error.</param>
    public void OnError(
        Exception error
    ) => throw error;

    /// <inheritdoc />
    public void OnNext(
        KeyValuePair<string, object?> value
    )
    {
        if (value.Value is DbContextEventData data
            && ReferenceEquals(data.Context, _context))
        {
            Compilations++;
            CompilationCommandOffsets.Add(Commands.Count);
        }
    }

    /// <summary>Starts context-filtered diagnostics after setup has completed.</summary>
    internal void Observe(
        DbContext context
    )
    {
        _context = context;

        // WHY: Each EF internal service provider owns one DiagnosticListener singleton. The process-wide
        // AllListeners stream also reports listeners that concurrent tests create on their own threads.
        var listener = (DiagnosticListener)context.GetService<DiagnosticSource>();
        _subscription = listener.Subscribe(this, name => name == CoreEventId.QueryCompilationStarting.Name);
    }

    /// <summary>Clears observations without changing the model, provider services, or query cache.</summary>
    internal void Reset()
    {
        Commands.Clear();
        _readers.Clear();
        Compilations = 0;
        CompilationCommandOffsets.Clear();
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default
    )
    {
        var observed = Record(command);
        _readers[eventData.CommandId] = observed;

        return ValueTask.FromResult(result);
    }

    /// <inheritdoc />
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        Record(command);

        return ValueTask.FromResult(result);
    }

    /// <inheritdoc />
    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default
    )
    {
        ActiveReaders++;

        return ValueTask.FromResult(result);
    }

    /// <inheritdoc />
    public override InterceptionResult DataReaderDisposing(
        DbCommand command,
        DataReaderDisposingEventData eventData,
        InterceptionResult result
    )
    {
        if (_readers.TryGetValue(eventData.CommandId, out var observed))
        {
            observed.ReadCalls = eventData.ReadCount;
            ActiveReaders--;
        }

        return result;
    }

    /// <summary>Retains SQL shape and physical parameter count without retaining provider objects.</summary>
    private ScaleCommand Record(
        DbCommand command
    )
    {
        var observed = new ScaleCommand(command.CommandText, command.Parameters.Count);
        Commands.Add(observed);

        return observed;
    }
}

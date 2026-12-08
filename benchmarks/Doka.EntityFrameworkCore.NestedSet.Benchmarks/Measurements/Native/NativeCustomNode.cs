namespace Doka.EntityFrameworkCore.NestedSet.Benchmarks;

/// <summary>An entity with custom names for keys, scope, parent and nested-set boundaries.</summary>
public class NativeCustomNode
{
    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId { get; init; }

    /// <summary>
    /// Gets or initializes application data that structural operations must not select or materialize.
    /// </summary>
    public string? Payload { get; init; }

    /// <summary>Gets or initializes the application-assigned primary key.</summary>
    public int NodeId { get; init; }

    /// <summary>Gets or initializes the left interval boundary.</summary>
    public long Start { get; init; }

    /// <summary>Gets or initializes the right interval boundary.</summary>
    public long End { get; init; }

    /// <summary>Gets or initializes the isolated forest scope.</summary>
    public int Tree { get; init; }

    /// <summary>Gets or initializes the direct parent key, or null for a root.</summary>
    public int? Parent { get; init; }

    /// <summary>Gets or initializes the zero-based depth from the forest root.</summary>
    public int Depth { get; init; }

    /// <summary>Gets or initializes the zero-based position among siblings.</summary>
    public long Position { get; init; }
}

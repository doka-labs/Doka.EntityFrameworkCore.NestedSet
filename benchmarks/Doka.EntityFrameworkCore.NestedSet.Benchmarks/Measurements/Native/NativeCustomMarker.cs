namespace Doka.EntityFrameworkCore.NestedSet.Benchmarks;

/// <summary>Represents application data composed atomically with hierarchy operations.</summary>
public sealed class NativeCustomMarker
{
    /// <summary>Gets or initializes the application-assigned identity.</summary>
    public int Id { get; init; }

    /// <summary>Gets or initializes application data whose tracked state remains owned by the caller.</summary>
    public string Value { get; init; } = "";
}

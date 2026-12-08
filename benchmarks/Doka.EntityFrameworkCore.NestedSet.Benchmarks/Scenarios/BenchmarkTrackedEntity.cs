namespace Doka.EntityFrameworkCore.NestedSet.Benchmarks;

/// <summary>Represents unchanged application entries that participate in save and mutation tracker scans.</summary>
public sealed class BenchmarkTrackedEntity
{
    /// <summary>Gets or initializes the assigned key of the tracked application entity.</summary>
    public int Id { get; init; }

    /// <summary>Gets or initializes application data retained while the hierarchy operation executes.</summary>
    public string Payload { get; init; } = string.Empty;
}

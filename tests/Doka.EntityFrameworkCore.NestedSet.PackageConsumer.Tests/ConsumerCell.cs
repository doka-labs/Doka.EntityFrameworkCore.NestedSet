namespace Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests;

/// <summary>Holds what happened when one consumer was restored, built and run.</summary>
/// <remarks>A step that did not run, because an earlier step failed, is null.</remarks>
internal sealed class ConsumerCell
{
    /// <summary>Gets the result of the restore.</summary>
    public TestProcessResult? Restore { get; init; }

    /// <summary>Gets the assets file of the restored consumer.</summary>
    public string? AssetsFile { get; set; }

    /// <summary>Gets the result of building the consumer.</summary>
    public TestProcessResult? Build { get; set; }

    /// <summary>Gets the result of running the consumer.</summary>
    public TestProcessResult? Run { get; set; }
}

namespace Doka.EntityFrameworkCore.NestedSet.Benchmarks.Tests;

/// <summary>Checks captured tracking state, role reads and unchanged-membership verification.</summary>
public sealed partial class TrackingMeasurementWorkloadTests
{
    /// <summary>
    /// Guard traversal preserves empty, singleton and both sides of the internal candidate-block boundary.
    /// </summary>
    /// <param name="candidates">The exact candidate population prepared outside measurement.</param>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(63)]
    [InlineData(64)]
    [InlineData(65)]
    public void VerifyUnchanged_CandidateBoundaries_RetainsCapturedMembership(
        int candidates
    )
    {
        // Arrange
        var benchmark = new TrackedIdentityMeasurementBenchmarks { Candidates = candidates };
        benchmark.Setup();
        try
        {
            // Act
            benchmark.VerifyUnchanged();

            // Assert
            benchmark.VerifyWorkload();
        }
        finally
        {
            benchmark.Cleanup();
        }
    }

    /// <summary>The structural read workload observes all six real mapped roles.</summary>
    [Fact]
    public void ReadRoles_LiveMappedValues_RetainsCompleteIndependentSum()
    {
        // Arrange
        var benchmark = new TypedPropertyReadMeasurementBenchmarks();
        benchmark.Setup();
        try
        {
            // Act
            var sum = benchmark.ReadRoles();

            // Assert
            Assert.Equal(11, sum);
            benchmark.VerifyWorkload();
        }
        finally
        {
            benchmark.Cleanup();
        }
    }

    /// <summary>The large scalar snapshot workload retains its original tracked population and model width.</summary>
    [Fact]
    public void Capture_TrackedScalars_RetainsCompletePopulation()
    {
        // Arrange
        var benchmark = new TrackerSnapshotMeasurementBenchmarks();
        benchmark.Setup();
        try
        {
            // Act
            var snapshot = benchmark.Capture();

            // WHY: VerifyWorkload is the workload's independent oracle for the complete tracked population.
            var oracle = Record.Exception(benchmark.VerifyWorkload);

            // Assert
            Assert.NotNull(snapshot);
            Assert.Null(oracle);
        }
        finally
        {
            benchmark.Cleanup();
        }
    }

    /// <summary>
    /// The independent-root workload captures all distinct input rows rather than reusing one identity.
    /// </summary>
    [Fact]
    public void CaptureRoots_IndependentEntries_RetainsEveryResult()
    {
        // Arrange
        var benchmark = new IndependentIdentityCaptureMeasurementBenchmarks();
        benchmark.Setup();

        // Act
        object identities;
        Exception? oracle;

        try
        {
            identities = benchmark.CaptureRoots();
        }
        finally
        {
            // WHY: The iteration cleanup is the benchmark's independent oracle that every root was captured; it
            // also releases the owned context, so it runs exactly once even when the capture itself fails.
            oracle = Record.Exception(benchmark.Cleanup);
        }

        // Assert
        Assert.NotNull(identities);
        Assert.Null(oracle);
    }
}

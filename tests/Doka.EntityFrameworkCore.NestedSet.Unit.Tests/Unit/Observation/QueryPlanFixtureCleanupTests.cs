namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>
/// Verifies evidence and fixture cleanup failures without acquiring database or filesystem resources.
/// </summary>
public sealed class QueryPlanFixtureCleanupTests
{
    /// <summary>Successful teardown writes evidence before cleaning up its owned resources.</summary>
    [Fact]
    public async Task CompleteFixtureAsync_SuccessfulTeardown_WritesBeforeCleanup()
    {
        // Arrange
        List<string> calls = [];

        // Act
        await QueryPlanTestSupport.CompleteFixtureAsync(
            () =>
            {
                calls.Add("write");

                return Task.CompletedTask;
            },
            () =>
            {
                calls.Add("cleanup");

                return Task.CompletedTask;
            });

        // Assert
        Assert.Equal(["write", "cleanup"], calls);
    }

    /// <summary>A lone writer failure retains its identity while cleanup still completes.</summary>
    /// <param name="synchronous">Whether the writer throws before returning its task.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompleteFixtureAsync_WriterFailureStill_CleansUpAndRetainsOriginalException(
        bool synchronous
    )
    {
        // Arrange
        var expected = new InvalidOperationException("Evidence failure.");
        var cleaned = false;
        Func<Task> write = synchronous
            ? () => throw expected
            : () => Task.FromException(expected);

        // Act
        var actual = await Record.ExceptionAsync(async () => await QueryPlanTestSupport.CompleteFixtureAsync(
            write,
            () =>
            {
                cleaned = true;

                return Task.CompletedTask;
            }));

        // Assert
        Assert.Same(expected, actual);
        Assert.True(cleaned);
    }

    /// <summary>A lone cleanup failure retains its identity after the evidence writer completed.</summary>
    /// <param name="synchronous">Whether cleanup throws before returning its task.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompleteFixtureAsync_CleanupFailure_RetainsOriginalException(
        bool synchronous
    )
    {
        // Arrange
        var expected = new InvalidOperationException("Cleanup failure.");
        var written = false;
        Func<Task> cleanup = synchronous
            ? () => throw expected
            : () => Task.FromException(expected);

        // Act
        var actual = await Record.ExceptionAsync(async () => await QueryPlanTestSupport.CompleteFixtureAsync(
            () =>
            {
                written = true;

                return Task.CompletedTask;
            },
            cleanup));

        // Assert
        Assert.Same(expected, actual);
        Assert.True(written);
    }

    /// <summary>Simultaneous writer and cleanup failures remain visible in their original operation order.</summary>
    [Fact]
    public async Task CompleteFixtureAsync_WriterAndCleanupFailures_AreBothPreserved()
    {
        // Arrange
        var writerFailure = new IOException("Evidence failure.");
        var cleanupFailure = new InvalidOperationException("Cleanup failure.");

        // Act
        var actual = await Record.ExceptionAsync(async () => await QueryPlanTestSupport.CompleteFixtureAsync(
            () => Task.FromException(writerFailure),
            () => Task.FromException(cleanupFailure)));

        // Assert
        var aggregate = Assert.IsType<AggregateException>(actual);
        Assert.Collection(
            aggregate.InnerExceptions,
            error => Assert.Same(writerFailure, error),
            error => Assert.Same(cleanupFailure, error));
    }

    /// <summary>
    /// Every failed database cleanup survives the single exception normally exposed by WhenAll await.
    /// </summary>
    [Fact]
    public async Task CompleteFixtureAsync_AllOwnedCleanupFailures_RemainVisible()
    {
        // Arrange
        var firstCleanupFailure = new InvalidOperationException("First database failure.");
        var secondCleanupFailure = new IOException("Second database failure.");

        // Act
        var actual = await Record.ExceptionAsync(async () => await QueryPlanTestSupport.CompleteFixtureAsync(
            () => Task.CompletedTask,
            () => Task.WhenAll(Task.FromException(firstCleanupFailure), Task.FromException(secondCleanupFailure))));

        // Assert
        var aggregate = Assert.IsType<AggregateException>(actual);
        Assert.Collection(
            aggregate.InnerExceptions,
            error => Assert.Same(firstCleanupFailure, error),
            error => Assert.Same(secondCleanupFailure, error));
    }

    /// <summary>
    /// An evidence failure precedes every failed database cleanup that WhenAll await alone would hide.
    /// </summary>
    [Fact]
    public async Task CompleteFixtureAsync_EvidenceAndAllCleanupFailures_RemainVisibleInOrder()
    {
        // Arrange
        var writerFailure = new IOException("Evidence failure.");
        var firstCleanupFailure = new InvalidOperationException("First database failure.");
        var secondCleanupFailure = new IOException("Second database failure.");

        // Act
        var actual = await Record.ExceptionAsync(async () => await QueryPlanTestSupport.CompleteFixtureAsync(
            () => Task.FromException(writerFailure),
            () => Task.WhenAll(Task.FromException(firstCleanupFailure), Task.FromException(secondCleanupFailure))));

        // Assert
        var aggregate = Assert.IsType<AggregateException>(actual);
        Assert.Collection(
            aggregate.InnerExceptions,
            error => Assert.Same(writerFailure, error),
            error => Assert.Same(firstCleanupFailure, error),
            error => Assert.Same(secondCleanupFailure, error));
    }

    /// <summary>An explicitly thrown aggregate is one original failure rather than a flattened replacement.</summary>
    [Fact]
    public async Task CompleteFixtureAsync_LoneExplicitAggregate_RetainsOriginalException()
    {
        // Arrange
        var expected = new AggregateException("Original aggregate.", new IOException("Nested failure."));

        // Act
        var actual = await Record.ExceptionAsync(async () => await QueryPlanTestSupport.CompleteFixtureAsync(
            () => Task.FromException(expected),
            () => Task.CompletedTask));

        // Assert
        Assert.Same(expected, actual);
    }

    /// <summary>Canceled evidence still triggers owned-resource cleanup before cancellation is propagated.</summary>
    [Fact]
    public async Task CompleteFixtureAsync_CanceledWriterStill_CleansUp()
    {
        // Arrange
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();
        var cleaned = false;

        // Act
        var actual = await Record.ExceptionAsync(async () => await QueryPlanTestSupport.CompleteFixtureAsync(
            () => Task.FromCanceled(canceled.Token),
            () =>
            {
                cleaned = true;

                return Task.CompletedTask;
            }));

        // Assert
        Assert.Equal(
            canceled.Token,
            Assert.IsAssignableFrom<OperationCanceledException>(actual)
                .CancellationToken);

        Assert.True(cleaned);
    }
}

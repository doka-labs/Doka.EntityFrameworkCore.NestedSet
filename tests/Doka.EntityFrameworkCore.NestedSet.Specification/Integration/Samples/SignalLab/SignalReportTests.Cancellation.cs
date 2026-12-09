using Doka.EntityFrameworkCore.NestedSet.Samples.SignalLab;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SignalReportTests
{
    /// <summary>Cancellation after the catalog prevents aggregate I/O and releases the owned snapshot.</summary>
    [Fact]
    public async Task ReadAsync_CancellationAfterCatalog_PreventsAggregateAndReleasesSnapshot()
    {
        // Arrange
        var probe = new SignalReportProbe();
        await using var context = await CreateContextAsync(
            probe,
            cancellationToken: TestContext.Current.CancellationToken);

        var data = await SignalReportDataset.CreateAsync(
            context,
            5,
            false,
            Guid.NewGuid(),
            TestContext.Current.CancellationToken);

        var request = data.Request();
        using var cancellation = new CancellationTokenSource();
        probe.Reset();

        // WHY: The probe belongs to this test's context and runs only inside the awaited Act, before the capture is
        // disposed.
        // ReSharper disable once AccessToDisposedClosure
        probe.AfterFirstReader = _ => cancellation.CancelAsync();

        // Act
        var error = await Record.ExceptionAsync(() => SignalReportBuilder.ReadAsync(
            context,
            request,
            cancellation.Token));

        // Assert
        Assert.IsAssignableFrom<OperationCanceledException>(error);
        Assert.True(cancellation.IsCancellationRequested);
        Assert.Single(probe.Readers);
        Assert.Equal(0, probe.Entities);
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Null(context.Database.CurrentTransaction);
    }
}

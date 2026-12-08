namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class OrderingTests
{
    /// <summary>Pre-cancellation rejects before either provider selection or the owned preparation callback.</summary>
    [Fact]
    public async Task PrepareAsync_CanceledSaveFixturePreparation_DoesNotInvokeCallback()
    {
        // Arrange
        await using var fixture = new SaveSemanticsFixture();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var invoked = false;

        // Act
        var failure = await Record.ExceptionAsync(() => fixture.PrepareAsync(
            "Unsupported",
            (_, _, _) =>
            {
                invoked = true;

                return Task.CompletedTask;
            },
            cancellation.Token));

        // Assert
        var canceled = Assert.IsAssignableFrom<OperationCanceledException>(failure);
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.False(invoked);
    }

    /// <summary>
    /// Canceled preparation releases its database, preserves token identity and permits a fresh retry.
    /// </summary>
    [Fact]
    public async Task PrepareAsync_SaveFixturePreparation_ForwardsCancellationAndRecovers()
    {
        // Arrange
        await using var fixture = new SaveSemanticsFixture();
        using var cancellation = new CancellationTokenSource();
        var tokens = new List<CancellationToken>();
        var initializations = new List<bool>();
        Func<TestDatabase, bool, CancellationToken, Task> prepare = async (_, firstUse, token) =>
        {
            tokens.Add(token);
            initializations.Add(firstUse);

            if (tokens.Count == 1)
            {
                // WHY: PrepareAsync runs the callback before its task completes; both calls are awaited before
                // disposal.
                // ReSharper disable once AccessToDisposedClosure
                await cancellation.CancelAsync();
                token.ThrowIfCancellationRequested();
            }
        };

        // Act
        var failure = await Record.ExceptionAsync(() => fixture.PrepareAsync(Engine, prepare, cancellation.Token));
        var database = await fixture.PrepareAsync(Engine, prepare, CancellationToken.None);
        await using var context = database.CreateContext();

        // WHY: EF composes the scalar query over a case-sensitive Value column on PostgreSQL.
        var available = await context
            .Database
            .SqlQueryRaw<int>("SELECT 1 AS \"Value\"")
            .SingleAsync(TestContext.Current.CancellationToken);

        // Assert
        var canceled = Assert.IsAssignableFrom<OperationCanceledException>(failure);
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
        Assert.Equal(2, tokens.Count);
        Assert.Equal(cancellation.Token, tokens[0]);
        Assert.Equal(CancellationToken.None, tokens[1]);
        Assert.All(initializations, Assert.True);
        Assert.Equal(1, available);
    }

    /// <summary>A canceled options clone rejects before reading fixture state and retains the original token.</summary>
    [Fact]
    public async Task CreateContextAsync_CanceledOrderingContextCreation_DoesNotReadFixtureState()
    {
        // Arrange
        await using var fixture = new OrderingFixture();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        // Act
        var failure = await Record.ExceptionAsync(() => fixture.CreateContextAsync(
            Engine,
            cancellationToken: cancellation.Token,
            mode: "Strict"));

        // Assert
        var canceled = Assert.IsAssignableFrom<OperationCanceledException>(failure);
        Assert.Equal(cancellation.Token, canceled.CancellationToken);
    }
}

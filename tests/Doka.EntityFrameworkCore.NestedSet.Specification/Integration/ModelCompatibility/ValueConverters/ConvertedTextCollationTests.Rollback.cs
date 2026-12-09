namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class ConvertedTextCollationTests
{
    /// <summary>
    /// A late callback failure with a custom reference converter restores rows and retains the caller's pending tracked
    /// change.
    /// </summary>
    [Fact]
    public async Task SaveNestedSetChangesAsync_ReferenceTextLateCallbackFailure_RestoresRows()
    {
        // Arrange
        await using var tree = await ArrangeReferenceTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var before = await SnapshotAsync<ReferenceTextKey, ReferenceTextKey?>(
            tree.Context,
            cancellationToken: TestContext.Current.CancellationToken);

        var child = await ArrangePendingReparentAsync(
            tree,
            ReferenceKey,
            ReferenceParent,
            cancellationToken: TestContext.Current.CancellationToken);

        var callbackRan = false;

        // Act
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => tree.Context.SaveNestedSetChangesAsync(
            true,
            async token =>
            {
                await tree.Context.SaveChangesAsync(false, token);
                callbackRan = true;

                throw new InvalidOperationException("Converted collation rollback probe.");
            },
            TestContext.Current.CancellationToken));

        // Assert
        Assert.True(callbackRan);
        await AssertRolledBackAsync(
            tree,
            new PendingRollback<ReferenceTextKey, ReferenceTextKey?>(failure, before, child, ReferenceParent("oThEr")),
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// A late callback failure with a custom value converter restores rows and retains the caller's pending tracked
    /// change.
    /// </summary>
    [Fact]
    public async Task SaveNestedSetChangesAsync_ValueTextLateCallbackFailure_RestoresRows()
    {
        // Arrange
        await using var tree = await ArrangeValueTreeAsync(cancellationToken: TestContext.Current.CancellationToken);

        var before = await SnapshotAsync<ValueTextKey, ValueTextKey?>(
            tree.Context,
            cancellationToken: TestContext.Current.CancellationToken);

        var child = await ArrangePendingReparentAsync(
            tree,
            ValueKey,
            ValueParent,
            cancellationToken: TestContext.Current.CancellationToken);

        var callbackRan = false;

        // Act
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => tree.Context.SaveNestedSetChangesAsync(
            true,
            async token =>
            {
                await tree.Context.SaveChangesAsync(false, token);
                callbackRan = true;

                throw new InvalidOperationException("Converted collation rollback probe.");
            },
            TestContext.Current.CancellationToken));

        // Assert
        Assert.True(callbackRan);
        await AssertRolledBackAsync(
            tree,
            new PendingRollback<ValueTextKey, ValueTextKey?>(failure, before, child, ValueParent("oThEr")),
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// A late callback failure with an explicit built-in enum converter restores rows and retains the caller's pending
    /// tracked change.
    /// </summary>
    [Fact]
    public async Task SaveNestedSetChangesAsync_ExplicitEnumTextLateCallbackFailure_RestoresRows()
    {
        // Arrange
        await using var tree = await ArrangeExplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var before = await SnapshotAsync<EnumTextKey, EnumTextKey?>(
            tree.Context,
            cancellationToken: TestContext.Current.CancellationToken);

        var child = await ArrangePendingReparentAsync(
            tree,
            EnumKey,
            EnumParent,
            cancellationToken: TestContext.Current.CancellationToken);

        var callbackRan = false;

        // Act
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => tree.Context.SaveNestedSetChangesAsync(
            true,
            async token =>
            {
                await tree.Context.SaveChangesAsync(false, token);
                callbackRan = true;

                throw new InvalidOperationException("Converted collation rollback probe.");
            },
            TestContext.Current.CancellationToken));

        // Assert
        Assert.True(callbackRan);
        await AssertRolledBackAsync(
            tree,
            new PendingRollback<EnumTextKey, EnumTextKey?>(failure, before, child, EnumParent("oThEr")),
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// A late callback failure with an implicit enum conversion restores rows and retains the caller's pending tracked
    /// change.
    /// </summary>
    [Fact]
    public async Task SaveNestedSetChangesAsync_ImplicitEnumTextLateCallbackFailure_RestoresRows()
    {
        // Arrange
        await using var tree = await ArrangeImplicitEnumTreeAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        var before = await SnapshotAsync<EnumTextKey, EnumTextKey?>(
            tree.Context,
            cancellationToken: TestContext.Current.CancellationToken);

        var child = await ArrangePendingReparentAsync(
            tree,
            EnumKey,
            EnumParent,
            cancellationToken: TestContext.Current.CancellationToken);

        var callbackRan = false;

        // Act
        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() => tree.Context.SaveNestedSetChangesAsync(
            true,
            async token =>
            {
                await tree.Context.SaveChangesAsync(false, token);
                callbackRan = true;

                throw new InvalidOperationException("Converted collation rollback probe.");
            },
            TestContext.Current.CancellationToken));

        // Assert
        Assert.True(callbackRan);
        await AssertRolledBackAsync(
            tree,
            new PendingRollback<EnumTextKey, EnumTextKey?>(failure, before, child, EnumParent("oThEr")),
            cancellationToken: TestContext.Current.CancellationToken);
    }
}

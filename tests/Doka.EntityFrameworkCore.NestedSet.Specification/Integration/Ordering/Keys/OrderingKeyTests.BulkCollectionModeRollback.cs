namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class OrderingKeyTests
{
    /// <summary>
    /// A late string input identity edit rolls back sorted imports under an application collection override.
    /// </summary>
    /// <param name="mode">The application's collection-translation preference.</param>
    [Theory]
    [MemberData(nameof(BulkCollectionModeCases))]
    public async Task InsertSubtreeAsync_LateStringIdentityEditUnderCollectionMode_RestoresInputsAndPersistedTrees(
        ParameterTranslationMode mode
    )
    {
        // Arrange
        await using var arranged = await CreateScenarioAsync<string, string?>(
            Engine,
            CollectionStringKey,
            cancellationToken: TestContext.Current.CancellationToken,
            alias: static value => value.ToUpperInvariant());

        var before = await SnapshotAsync(arranged.Nodes, cancellationToken: TestContext.Current.CancellationToken);
        var table = arranged.Context.Model.FindEntityType(typeof(OrderingKeyNode<string, string?>))!.GetTableName()!;
        var probe = new BulkIntervalRefreshProbe(table);
        await using var scenario = ArrangeCollectionModeScenario(
            arranged,
            Engine,
            mode,
            static value => value.ToUpperInvariant(),
            probe);

        var import = ArrangeEditedImport(scenario, probe, static node => node.Id = "Edited-import-key");

        // Act
        var error = await Record.ExceptionAsync(() => scenario.Tree.InsertSubtreeAsync(
            import.Branch,
            scenario.Reference(1),
            TestContext.Current.CancellationToken));

        probe.Inserted = false;

        // Assert
        await AssertIdentityEditRolledBackAsync(
            scenario,
            error,
            probe,
            before,
            import,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// A late binary input identity edit rolls back sorted imports under an application collection override.
    /// </summary>
    /// <param name="mode">The application's collection-translation preference.</param>
    [Theory]
    [MemberData(nameof(BulkCollectionModeCases))]
    public async Task InsertSubtreeAsync_LateBinaryIdentityEditUnderCollectionMode_RestoresInputsAndPersistedTrees(
        ParameterTranslationMode mode
    )
    {
        // Arrange
        await using var arranged = await CreateScenarioAsync<byte[], byte[]?>(
            Engine,
            BinaryKey,
            cancellationToken: TestContext.Current.CancellationToken,
            alias: null);

        var before = await SnapshotAsync(arranged.Nodes, cancellationToken: TestContext.Current.CancellationToken);
        var table = arranged.Context.Model.FindEntityType(typeof(OrderingKeyNode<byte[], byte[]?>))!.GetTableName()!;
        var probe = new BulkIntervalRefreshProbe(table);
        await using var scenario = ArrangeCollectionModeScenario(arranged, Engine, mode, null, probe);
        var import = ArrangeEditedImport(scenario, probe, static node => node.Id[1] = 0xFE);

        // Act
        var error = await Record.ExceptionAsync(() => scenario.Tree.InsertSubtreeAsync(
            import.Branch,
            scenario.Reference(1),
            TestContext.Current.CancellationToken));

        probe.Inserted = false;

        // Assert
        await AssertIdentityEditRolledBackAsync(
            scenario,
            error,
            probe,
            before,
            import,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Creates a sorted import whose root identity is edited only after its writes and key snapshots complete.
    /// </summary>
    /// <param name="scenario">The scenario whose key factory creates the imported nodes.</param>
    /// <param name="probe">The probe whose refresh boundary applies the edit.</param>
    /// <param name="edit">Replaces the string identity or mutates the binary identity in place.</param>
    /// <returns>The imported branch, its nodes and their exact original input state.</returns>
    private static EditedImport<TKey, TParent> ArrangeEditedImport<TKey, TParent>(
        KeyScenario<TKey, TParent> scenario,
        BulkIntervalRefreshProbe probe,
        Action<OrderingKeyNode<TKey, TParent>> edit
    )
        where TKey : notnull
    {
        var root = scenario.Node(6, "Same");
        root.Scope = 17;
        root.Left = 71;
        root.Right = 72;
        var child = scenario.Node(20, "Alpha");
        var later = scenario.Node(21, "Zulu");
        OrderingKeyNode<TKey, TParent>[] imported = [root, child, later];
        var branch = new NestedSetBranch<OrderingKeyNode<TKey, TParent>>(
            root,
            [
                new NestedSetBranch<OrderingKeyNode<TKey, TParent>>(later),
                new NestedSetBranch<OrderingKeyNode<TKey, TParent>>(child),
            ]);

        scenario.Context.SavedChanges += (_, _) => probe.Inserted = true;

        // WHY: This reader boundary follows the INSERT and ordering writes. Editing only the caller's identity
        // leaves persisted rows intact and proves that a late verification failure restores the whole operation.
        probe.BeforeRefresh = (_, refreshToken) =>
        {
            refreshToken.ThrowIfCancellationRequested();
            edit(root);

            return Task.CompletedTask;
        };

        return new EditedImport<TKey, TParent>(branch, imported, InputSnapshots(imported));
    }

    /// <summary>
    /// Asserts the concurrency rejection, unchanged persisted rows and fully restored input instances.
    /// </summary>
    /// <param name="scenario">The scenario that attempted the import.</param>
    /// <param name="error">The exception recorded from the import.</param>
    /// <param name="probe">The probe that observed the interval refresh.</param>
    /// <param name="before">The persisted rows captured before the import.</param>
    /// <param name="import">The attempted import and its original input state.</param>
    /// <param name="cancellationToken">The caller's token for the read-only verification queries.</param>
    private static async Task AssertIdentityEditRolledBackAsync<TKey, TParent>(
        KeyScenario<TKey, TParent> scenario,

        // WHY: This Assert helper reads the parameter only inside assertions, which is its whole purpose.
        // ReSharper disable once ParameterOnlyUsedForPreconditionCheck.Local
        Exception? error,

        // WHY: This Assert helper reads the parameter only inside assertions, which is its whole purpose.
        // ReSharper disable once ParameterOnlyUsedForPreconditionCheck.Local
        BulkIntervalRefreshProbe probe,
        KeySnapshot[] before,
        EditedImport<TKey, TParent> import,
        CancellationToken cancellationToken
    )
        where TKey : notnull
    {
        Assert.IsType<DbUpdateConcurrencyException>(error);
        Assert.Single(probe.Commands);
        Assert.Equal(before, await SnapshotAsync(scenario.Nodes, cancellationToken: cancellationToken));
        Assert.Equal(import.Original, InputSnapshots(import.Imported));
        Assert.Empty(scenario.Context.ChangeTracker.Entries());
        await AssertIntegrityAsync(scenario, cancellationToken: cancellationToken);
    }

    /// <summary>Captures the exact identities, coordinates and payload of input instances.</summary>
    /// <param name="nodes">The caller-owned input instances.</param>
    /// <returns>One snapshot per input instance in input order.</returns>
    private static KeySnapshot[] InputSnapshots<TKey, TParent>(
        OrderingKeyNode<TKey, TParent>[] nodes
    )
        where TKey : notnull => nodes
        .Select(node => new KeySnapshot(
            ExactCollectionIdentity(node.Id),
            node.Scope,
            node.TreeId,
            node.ParentId is { } parent
                ? ExactCollectionIdentity(parent)
                : null,
            node.Name,
            node.Left,
            node.Right,
            node.Depth,
            node.Position))
        .ToArray();

    /// <summary>Preserves original casing as well as binary contents when checking rollback representations.</summary>
    /// <param name="value">The original or restored native identity.</param>
    /// <returns>The exact string value or binary bytes.</returns>
    private static string ExactCollectionIdentity(
        object value
    ) => value is byte[] bytes
        ? Convert.ToHexString(bytes)
        : (string)value;

    /// <summary>Holds a sorted import whose root identity is edited during its interval refresh.</summary>
    /// <param name="Branch">The imported branch.</param>
    /// <param name="Imported">The imported input instances.</param>
    /// <param name="Original">The exact input state before the import.</param>
    private sealed record EditedImport<TKey, TParent>(
        NestedSetBranch<OrderingKeyNode<TKey, TParent>> Branch,
        OrderingKeyNode<TKey, TParent>[] Imported,
        KeySnapshot[] Original
    )
        where TKey : notnull;
}

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class OrderingKeyTests
{
    /// <summary>Gets both application collection-translation overrides of the sorted import cases.</summary>
    public static TheoryData<ParameterTranslationMode> BulkCollectionModeCases =>
    [
        ParameterTranslationMode.Constant,
        ParameterTranslationMode.Parameter,
    ];

    /// <summary>
    /// Sorted imports refresh every imported string key without adopting the application's collection mode.
    /// </summary>
    /// <param name="mode">The application's collection-translation preference.</param>
    [Theory]
    [MemberData(nameof(BulkCollectionModeCases))]
    public async Task InsertSubtreeAsync_SortedStringKeysUnderCollectionMode_RetainParameterizedNativeKeys(
        ParameterTranslationMode mode
    )
    {
        // Arrange
        await using var arranged = await CreateScenarioAsync<string, string?>(
            Engine,
            CollectionStringKey,
            cancellationToken: TestContext.Current.CancellationToken,
            alias: static value => value.ToUpperInvariant());

        var otherRootBefore = await SnapshotAsync(
            arranged.Tree.TreeContaining(arranged.Reference(9)),
            cancellationToken: TestContext.Current.CancellationToken);

        var probe = new EnterpriseProbe();
        await using var scenario = ArrangeCollectionModeScenario(
            arranged,
            Engine,
            mode,
            static value => value.ToUpperInvariant(),
            probe);

        var (branch, imported) = ArrangeSortedImport(scenario);

        // Act
        await scenario.Tree.InsertSubtreeAsync(branch, scenario.Reference(1), TestContext.Current.CancellationToken);

        // Assert
        await AssertSortedImportRefreshAsync(
            scenario,
            otherRootBefore,
            imported,
            probe,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Sorted imports refresh every imported binary key without adopting the application's collection mode.
    /// </summary>
    /// <param name="mode">The application's collection-translation preference.</param>
    [Theory]
    [MemberData(nameof(BulkCollectionModeCases))]
    public async Task InsertSubtreeAsync_SortedBinaryKeysUnderCollectionMode_RetainParameterizedNativeKeys(
        ParameterTranslationMode mode
    )
    {
        // Arrange
        await using var arranged = await CreateScenarioAsync<byte[], byte[]?>(
            Engine,
            BinaryKey,
            cancellationToken: TestContext.Current.CancellationToken,
            alias: null);

        var otherRootBefore = await SnapshotAsync(
            arranged.Tree.TreeContaining(arranged.Reference(9)),
            cancellationToken: TestContext.Current.CancellationToken);

        var probe = new EnterpriseProbe();
        await using var scenario = ArrangeCollectionModeScenario(arranged, Engine, mode, null, probe);
        var (branch, imported) = ArrangeSortedImport(scenario);

        // Act
        await scenario.Tree.InsertSubtreeAsync(branch, scenario.Reference(1), TestContext.Current.CancellationToken);

        // Assert
        await AssertSortedImportRefreshAsync(
            scenario,
            otherRootBefore,
            imported,
            probe,
            cancellationToken: TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Creates a scenario over the arranged rows whose context uses the application's collection override.
    /// </summary>
    /// <typeparam name="TKey">The actual string or binary principal key.</typeparam>
    /// <typeparam name="TParent">The matching nullable parent representation.</typeparam>
    /// <param name="arranged">The scenario whose rows and key factory are reused.</param>
    /// <param name="engine">The fixture-owned relational engine.</param>
    /// <param name="mode">The application's collection-translation override.</param>
    /// <param name="alias">An optional provider-equivalent parent reference.</param>
    /// <param name="probe">Observes the commands of the returned scenario's context.</param>
    /// <returns>A scenario over the same database that the caller owns.</returns>
    private static KeyScenario<TKey, TParent> ArrangeCollectionModeScenario<TKey, TParent>(
        KeyScenario<TKey, TParent> arranged,
        string engine,
        ParameterTranslationMode mode,
        Func<TKey, TKey>? alias,
        IInterceptor probe
    )
        where TKey : notnull
    {
        var providerOptions = ModelCompatibilityDatabase.Options<OrderingKeyContext>(
            engine,
            arranged.Context.Database.GetConnectionString()!,
            mode);

        var options = new DbContextOptionsBuilder<OrderingKeyContext>(providerOptions).AddInterceptors(probe)
            .Options;

        return new KeyScenario<TKey, TParent>(new OrderingKeyContext(options), arranged.Key, alias)
        {
            OtherBefore = arranged.OtherBefore,
        };
    }

    /// <summary>Creates a sorted import whose children arrive in reverse native order below node 1.</summary>
    /// <param name="scenario">The scenario whose key factory creates the imported nodes.</param>
    /// <returns>The imported branch and its three nodes.</returns>
    private static (NestedSetBranch<OrderingKeyNode<TKey, TParent>> Branch, OrderingKeyNode<TKey, TParent>[] Imported)
        ArrangeSortedImport<TKey, TParent>(
            KeyScenario<TKey, TParent> scenario
        )
        where TKey : notnull
    {
        var importedRoot = scenario.Node(6, "Same");
        var later = scenario.Node(20, "Zulu");
        var earlier = scenario.Node(21, "Alpha");
        var branch = new NestedSetBranch<OrderingKeyNode<TKey, TParent>>(
            importedRoot,
            [
                new NestedSetBranch<OrderingKeyNode<TKey, TParent>>(later),
                new NestedSetBranch<OrderingKeyNode<TKey, TParent>>(earlier),
            ]);

        return (branch, [importedRoot, later, earlier]);
    }

    /// <summary>
    /// Asserts the sorted tree, the persisted imported rows and one refresh that bound every imported key.
    /// </summary>
    /// <param name="scenario">The scenario that performed the import.</param>
    /// <param name="otherRootBefore">The other root's tree captured before the import.</param>
    /// <param name="imported">The imported nodes.</param>
    /// <param name="probe">The probe that captured the import's commands.</param>
    /// <param name="cancellationToken">The caller's token for the read-only verification queries.</param>
    private static async Task AssertSortedImportRefreshAsync<TKey, TParent>(
        KeyScenario<TKey, TParent> scenario,
        KeySnapshot[] otherRootBefore,
        OrderingKeyNode<TKey, TParent>[] imported,
        EnterpriseProbe probe,
        CancellationToken cancellationToken
    )
        where TKey : notnull
    {
        await AssertChildrenAsync(scenario, 1, [2, 3, 4, 6], cancellationToken: cancellationToken);
        await AssertChildrenAsync(scenario, 6, [20, 21], cancellationToken: cancellationToken);
        await AssertIntegrityAsync(scenario, cancellationToken: cancellationToken);
        Assert.Equal(
            otherRootBefore,
            await SnapshotAsync(
                scenario.Tree.TreeContaining(scenario.Reference(9)),
                cancellationToken: cancellationToken));

        var persisted = await SnapshotAsync(
            scenario.Tree.TreeContaining(scenario.Reference(1)),
            cancellationToken: cancellationToken);

        Assert.All(
            imported,
            node =>
            {
                var actual = Assert.Single(persisted, row => row.Id == Identity(node.Id));
                Assert.Equal(
                    (actual.Scope, actual.TreeId, actual.Parent, actual.Left, actual.Right, actual.Depth,
                        actual.Position),
                    (node.Scope, node.TreeId, node.ParentId is { } parent
                        ? Identity(parent)
                        : null, node.Left, node.Right, node.Depth, node.Position));

                Assert.Equal(
                    EntityState.Detached,
                    scenario.Context.Entry(node)
                        .State);
            });

        var refreshIndexes = probe
            .Commands
            .Select((command, index) => (command, index))
            .Where(item => item.command.Contains(NestedSetDiagnostics.BulkRefreshTag, StringComparison.Ordinal))
            .Select(item => item.index)
            .ToArray();

        var refreshIndex = Assert.Single(refreshIndexes);
        var parameters = probe.ParameterValues[refreshIndex];

        // WHY: Existing sibling subtrees can split the import interval after native ordering. This refresh must
        // select exactly the imported keys with scalar bindings regardless of application collection settings.
        Assert.All(
            imported,
            node => Assert.Contains(
                parameters,
                value => value is string or byte[] && Identity(value) == Identity(node.Id)));
    }

    /// <summary>Extends the arranged string key set with two distinct imported child identities.</summary>
    /// <param name="index">The arranged or imported node number.</param>
    /// <returns>A deterministic principal key using the actual case-insensitive mapping.</returns>
    private static string CollectionStringKey(
        int index
    ) => index >= 20
        ? "Imported-" + index.ToString("D2", CultureInfo.InvariantCulture)
        : StringKey(index);
}

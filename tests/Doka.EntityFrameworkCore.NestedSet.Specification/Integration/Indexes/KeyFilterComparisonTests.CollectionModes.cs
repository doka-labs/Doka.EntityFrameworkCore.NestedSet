namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class KeyFilterComparisonTests
{
    /// <summary>Gets every application collection override with and without a persisted requested key.</summary>
    public static TheoryData<ParameterTranslationMode, bool> CollectionModeCases
    {
        get
        {
            var cases = new TheoryData<ParameterTranslationMode, bool>();

            foreach (var mode in new[] { ParameterTranslationMode.Constant, ParameterTranslationMode.Parameter })
            {
                cases.Add(mode, true);
                cases.Add(mode, false);
            }

            return cases;
        }
    }

    /// <summary>
    /// Structural string membership stays parameterized and exact even when application queries use another
    /// mode.
    /// </summary>
    /// <param name="mode">The application's collection-translation preference.</param>
    /// <param name="includeExisting">Whether one requested key identifies a persisted row.</param>
    [Theory]
    [MemberData(nameof(CollectionModeCases))]
    public async Task Matches_StringKeysUnderCollectionMode_StayParameterizedNativeMembership(
        ParameterTranslationMode mode,
        bool includeExisting
    )
    {
        // Arrange
        var probe = new EnterpriseProbe();
        await using var context = await ArrangeCollectionModeAsync<TextNode, string>(
            Engine,
            mode,
            StringCollectionKey,
            static id => new TextNode
            {
                Id = id,
                Tree = "scope",
                TreeId = Guid.NewGuid(),
                Left = 1,
                Right = 2,
            },
            probe,
            cancellationToken: TestContext.Current.CancellationToken);

        string[] requested =
        [
            StringCollectionKey(
                includeExisting
                    ? 1
                    : 4),
            StringCollectionKey(5),
        ];

        if (Engine != "PostgreSql")
        {
            // WHY: SQLite, Doka and the SQL Server fixture compare these string principals case-insensitively.
            // The default PostgreSQL fixture is case-sensitive; its explicit CI ordering model is covered below.
            requested = requested
                .Select(static value => value.ToLowerInvariant())
                .ToArray();
        }

        var keyProperty = context.Model.FindEntityType(typeof(TextNode))!.FindProperty("Id")!;

        // Act
        var found = await context
            .Set<TextNode>()
            .Where(NestedSetKeyFilter<TextNode>.Matches(keyProperty, requested))
            .Select(node => EF.Property<string>(node, "Id"))
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        AssertParameterizedMembership(
            includeExisting
                ? StringCollectionKey(1)
                : null,
            found,
            requested,
            probe);
    }

    /// <summary>
    /// Structural binary membership stays parameterized and exact even when application queries use another
    /// mode.
    /// </summary>
    /// <param name="mode">The application's collection-translation preference.</param>
    /// <param name="includeExisting">Whether one requested key identifies a persisted row.</param>
    [Theory]
    [MemberData(nameof(CollectionModeCases))]
    public async Task Matches_BinaryKeysUnderCollectionMode_StayParameterizedNativeMembership(
        ParameterTranslationMode mode,
        bool includeExisting
    )
    {
        // Arrange
        var probe = new EnterpriseProbe();
        await using var context = await ArrangeCollectionModeAsync<BinaryNode, byte[]>(
            Engine,
            mode,
            BinaryCollectionKey,
            static id => new BinaryNode
            {
                Id = id,
                Tree = 1,
                TreeId = Guid.NewGuid(),
                Left = 1,
                Right = 2,
            },
            probe,
            cancellationToken: TestContext.Current.CancellationToken);

        byte[][] requested =
        [
            BinaryCollectionKey(
                includeExisting
                    ? 1
                    : 4),
            BinaryCollectionKey(5),
        ];

        var keyProperty = context.Model.FindEntityType(typeof(BinaryNode))!.FindProperty("Id")!;

        // Act
        var found = await context
            .Set<BinaryNode>()
            .Where(NestedSetKeyFilter<BinaryNode>.Matches(keyProperty, requested))
            .Select(node => EF.Property<byte[]>(node, "Id"))
            .ToArrayAsync(TestContext.Current.CancellationToken);

        // Assert
        AssertParameterizedMembership(
            includeExisting
                ? BinaryCollectionKey(1)
                : null,
            found,
            requested,
            probe);
    }

    /// <summary>
    /// Seeds three native leaf trees and creates a context that uses the application's collection override.
    /// </summary>
    /// <typeparam name="TEntity">The existing native-key fixture entity.</typeparam>
    /// <typeparam name="TKey">The unconverted string or binary identity.</typeparam>
    /// <param name="engine">The fixture-owned relational engine.</param>
    /// <param name="mode">The application's collection-translation override.</param>
    /// <param name="createKey">Creates distinct native values with independent binary storage.</param>
    /// <param name="createNode">Creates valid independent leaf trees using the actual fixture mapping.</param>
    /// <param name="probe">Captures the commands and parameter values of the returned context.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    /// <returns>A context over the seeded rows with the given override and the probe as interceptor.</returns>
    private async Task<TreeContext> ArrangeCollectionModeAsync<TEntity, TKey>(
        string engine,
        ParameterTranslationMode mode,
        Func<int, TKey> createKey,
        Func<TKey, TEntity> createNode,
        EnterpriseProbe probe,
        CancellationToken cancellationToken
    )
        where TEntity : class
    {
        var database = await _fixture.ResetAsync(engine, cancellationToken: cancellationToken);
        await using var setup = database.CreateContext();

        foreach (var index in Enumerable.Range(1, 3))
        {
            await setup.AddAsync(createNode(createKey(index)), cancellationToken);
        }

        await setup.SavePrecomputedHierarchyAsync(cancellationToken);
        var providerOptions = ModelCompatibilityDatabase.Options<TreeContext>(
            engine,
            setup.Database.GetConnectionString()!,
            mode);

        var options = new DbContextOptionsBuilder<TreeContext>(providerOptions).AddInterceptors(probe)
            .Options;

        return new TreeContext(options);
    }

    /// <summary>Creates the distinct native string key of one seeded or missing row number.</summary>
    private static string StringCollectionKey(
        int index
    ) => "Collection-" + index.ToString("D2", CultureInfo.InvariantCulture);

    /// <summary>Creates the distinct native binary key of one seeded or missing row number.</summary>
    private static byte[] BinaryCollectionKey(
        int index
    ) => [0, (byte)index, 0xFF];

    /// <summary>
    /// Asserts the exact membership result and that every requested key was bound as its own scalar parameter.
    /// </summary>
    /// <param name="expected">The persisted key the query must return, or null when no requested key exists.</param>
    /// <param name="found">The keys returned by the membership query.</param>
    /// <param name="requested">The keys passed to the membership filter.</param>
    /// <param name="probe">The probe that captured the single executed command.</param>
    private static void AssertParameterizedMembership<TKey>(
        TKey? expected,
        TKey[] found,
        TKey[] requested,
        EnterpriseProbe probe
    )
        where TKey : class
    {
        if (expected is null)
        {
            Assert.Empty(found);
        }
        else
        {
            Assert.Equal(CollectionIdentity(expected), CollectionIdentity(Assert.Single(found)));
        }

        Assert.Single(probe.Commands);
        var parameters = Assert.Single(probe.ParameterValues);

        // WHY: Correct rows alone cannot expose an application Constant override. Scalar bindings prove that
        // neither literal embedding nor one JSON/array parameter replaced the library's bounded key parameters.
        Assert.All(
            requested,
            key => Assert.Contains(
                parameters,
                actual => actual is string or byte[] && CollectionIdentity(actual) == CollectionIdentity(key)));
    }

    /// <summary>Compares native identities by value while excluding serialized collection containers.</summary>
    /// <param name="value">The scalar string or binary value.</param>
    /// <returns>The exact textual or binary contents.</returns>
    private static string CollectionIdentity(
        object value
    ) => value is byte[] bytes
        ? Convert.ToHexString(bytes)
        : (string)value;
}

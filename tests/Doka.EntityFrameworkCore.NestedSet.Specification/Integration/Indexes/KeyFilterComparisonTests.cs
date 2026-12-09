using System.Linq.Expressions;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Compares portable bounded key predicates against each provider's native collection translation.</summary>
public abstract partial class KeyFilterComparisonTests : ProviderTest
{
    private readonly KeyFilterComparisonFixture _fixture;

    /// <summary>
    /// Shares immutable comparison rows while sibling native-mapping cases retain their resettable rows.
    /// </summary>
    protected KeyFilterComparisonTests(
        IProviderFixture<KeyFilterComparisonFixture> fixture
    ) : base(fixture)
    {
        _fixture = fixture.Value;
    }

    /// <summary>Gets separately discoverable key representations and membership cardinalities.</summary>
    public static TheoryData<string, int> ComparisonCases
    {
        get
        {
            var cases = new TheoryData<string, int>();

            foreach (var count in new[] { 0, 1, 2, 64 })
            {
                foreach (var representation in new[] { "Int32", "Guid", "Binary", "String" })
                {
                    cases.Add(representation, count);
                }
            }

            return cases;
        }
    }

    /// <summary>Three query forms preserve equality for one native key representation and cardinality.</summary>
    /// <param name="representation">The independently discovered mapped key representation.</param>
    /// <param name="count">The requested number of distinct existing keys.</param>
    [Theory]
    [MemberData(nameof(ComparisonCases))]
    public async Task Matches_SeededKeyRepresentations_EqualNativeContainsAndBalancedEquality(
        string representation,
        int count
    )
    {
        // Arrange
        var database = await _fixture.ComparisonAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        var compare = ArrangeSeededComparison(representation, count);
        var probe = new EnterpriseProbe(captureParameterBindings: true);
        await using var context = database.CreateContext(probe);
        var evidence = new List<string>();
        var expected = representation == "String" && Engine == "PostgreSql"
            ? 0
            : count;

        // Act
        var (equality, contains, production) = await compare(
            context,
            probe,
            Engine,
            evidence,
            TestContext.Current.CancellationToken);

        _fixture.RecordEvidence(representation, count, evidence);

        // Assert
        Assert.Equal(expected, equality.Length);
        Assert.Equal(equality, contains);
        Assert.Equal(equality, production);
        Assert.All(probe.Commands, sql => Assert.DoesNotContain("SELECT *", sql, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Selects the seeded keys of one representation and binds them to its mapped key property.</summary>
    /// <param name="representation">The name of the key representation under test.</param>
    /// <param name="count">The number of keys in the filter.</param>
    /// <returns>The comparison of the three query forms over the selected seeded keys.</returns>
    private static KeyComparison ArrangeSeededComparison(
        string representation,
        int count
    ) => representation switch
    {
        "Int32" => ArrangeComparison<TreeNode, int>(nameof(TreeNode.NodeId), SeededKeys(count, static value => value)),
        "Guid" => ArrangeComparison<GuidNode, Guid>(
            nameof(GuidNode.Id),
            SeededKeys(
                count,
                static value => new Guid(
                    value,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0,
                    0))),
        "Binary" => ArrangeComparison<BinaryNode, byte[]>(
            nameof(BinaryNode.Id),
            SeededKeys(count, BitConverter.GetBytes)),
        "String" => ArrangeComparison<TextNode, string>(
            nameof(TextNode.Id),
            SeededKeys(count, static value => $"Node-{value:D4}".ToLowerInvariant())),
        _ => throw new ArgumentOutOfRangeException(nameof(representation)),
    };

    /// <summary>Creates the keys of every fourth seeded row, starting with the first one.</summary>
    /// <param name="count">The number of keys in the filter.</param>
    /// <param name="createKey">Creates the key for a seeded row number.</param>
    /// <returns>The distinct keys of existing seeded rows.</returns>
    private static TKey[] SeededKeys<TKey>(
        int count,
        Func<int, TKey> createKey
    ) => Enumerable
        .Range(0, count)
        .Select(index => createKey(index * 4 + 1))
        .ToArray();

    /// <summary>Binds the typed entity, key property and keys of one comparison to the shared query forms.</summary>
    /// <param name="property">The name of the compared key property.</param>
    /// <param name="keys">The keys of the filter.</param>
    /// <returns>The comparison of the three query forms over the given keys.</returns>
    private static KeyComparison ArrangeComparison<TEntity, TKey>(
        string property,
        TKey[] keys
    )
        where TEntity : class => (context, probe, engine, evidence, cancellationToken) => CompareAsync<TEntity, TKey>(
        context,
        probe,
        engine,
        property,
        keys,
        evidence,
        cancellationToken: cancellationToken);

    /// <summary>
    /// Warms each shape once, records a second execution, and retains its generated SQL and native plan.
    /// </summary>
    /// <param name="context">The context that runs the database work.</param>
    /// <param name="probe">Captures the executed commands.</param>
    /// <param name="engine">The real database engine used by the case.</param>
    /// <param name="property">The name of the compared key property.</param>
    /// <param name="keys">The keys of the filter.</param>
    /// <param name="evidence">Receives the plan evidence of each query.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    private static async Task<(string[] Equality, string[] Contains, string[] Production)> CompareAsync<TEntity, TKey>(
        DbContext context,
        EnterpriseProbe probe,
        string engine,
        string property,
        TKey[] keys,
        List<string> evidence,
        CancellationToken cancellationToken
    )
        where TEntity : class
    {
        var equality = context
            .Set<TEntity>()
            .Where(BalancedEquality<TEntity, TKey>(property, keys));

        var contains = context
            .Set<TEntity>()
            .Where(node => Enumerable.Contains(keys, EF.Property<TKey>(node, property)));

        var mappedProperty = context.Model.FindEntityType(typeof(TEntity))!.FindProperty(property)!;
        var production = context
            .Set<TEntity>()
            .Where(NestedSetKeyFilter<TEntity>.Matches(mappedProperty, keys));

        var results = new string[3][];
        var queries = new[] { equality, contains, production };

        for (var index = 0; index < queries.Length; index++)
        {
            await queries[index]
                .Select(node => EF.Property<TKey>(node, property))
                .ToArrayAsync(cancellationToken);

            var commandIndex = probe.Commands.Count;
            var start = Stopwatch.GetTimestamp();
            var rows = await queries[index]
                .Select(node => EF.Property<TKey>(node, property))
                .ToArrayAsync(cancellationToken);

            var elapsed = Stopwatch.GetElapsedTime(start)
                .TotalMilliseconds;

            results[index] = rows
                .Select(value => value is byte[] bytes
                    ? Convert.ToHexString(bytes)
                    : value!.ToString()!)
                .Order(StringComparer.Ordinal)
                .ToArray();

            var plan = await QueryPlanTestSupport.ExplainAsync(
                context,
                probe,
                commandIndex,
                engine,
                cancellationToken: cancellationToken);

            var shape = index == 0
                ? "equality"
                : index == 1
                    ? "contains"
                    : "production";

            evidence.Add(
                $"entity={typeof(TEntity).Name}; shape={shape}; "
                + $"keys={keys.Length}; rows={rows.Length}; observed_ms={elapsed:F3}\n"
                + probe.Commands[commandIndex]
                + "\n"
                + plan);
        }

        return (results[0], results[1], results[2]);
    }

    /// <summary>
    /// Keeps the pre-optimization predicate independent of the production implementation under comparison.
    /// </summary>
    private static Expression<Func<TEntity, bool>> BalancedEquality<TEntity, TKey>(
        string property,
        TKey[] keys
    )
        where TEntity : class
    {
        var parameter = Expression.Parameter(typeof(TEntity), "node");
        var access = NestedSetExpressions.Property(parameter, property, typeof(TKey));

        return Expression.Lambda<Func<TEntity, bool>>(Combine(0, keys.Length), parameter);

        Expression Combine(
            int start,
            int count
        )
        {
            if (count == 0)
            {
                return Expression.Constant(false);
            }

            if (count == 1)
            {
                var value = keys[start];
                Expression<Func<TKey>> captured = () => value;

                return Expression.Equal(access, captured.Body);
            }

            var half = count / 2;

            return Expression.OrElse(Combine(start, half), Combine(start + half, count - half));
        }
    }

    /// <summary>Runs the balanced-equality, Contains and production query forms over arranged keys.</summary>
    /// <param name="context">The context that runs the database work.</param>
    /// <param name="probe">Captures the executed commands.</param>
    /// <param name="engine">The real database engine used by the case.</param>
    /// <param name="evidence">Receives the plan evidence of each query.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    /// <returns>The ordered textual keys returned by each query form.</returns>
    private delegate Task<(string[] Equality, string[] Contains, string[] Production)> KeyComparison(
        DbContext context,
        EnterpriseProbe probe,
        string engine,
        List<string> evidence,
        CancellationToken cancellationToken
    );
}

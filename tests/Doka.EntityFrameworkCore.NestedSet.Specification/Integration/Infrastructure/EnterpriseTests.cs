namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Verifies transaction composition, compact structural reads and bounded repair writes.</summary>
public abstract partial class EnterpriseTests : ProviderTest
{
    private readonly RelationalFixture _fixture;

    /// <summary>Creates a case using an independently isolated fixture-owned database.</summary>
    /// <param name="fixture">The fixture owning one lazily started database per engine.</param>
    protected EnterpriseTests(
        IProviderFixture<RelationalFixture> fixture
    ) : base(fixture)
    {
        _fixture = fixture.Value;
    }

    /// <summary>Captures all mutable structure without including application payload in comparisons.</summary>
    /// <param name="context">The context that runs the database work.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    private static Task<NodeState[]> SnapshotAsync(
        TreeContext context,
        CancellationToken cancellationToken
    ) => context
        .Set<TreeNode>()
        .AsNoTracking()
        .OrderBy(node => node.NodeId)
        .Select(node => new NodeState(
            node.NodeId,
            node.Start,
            node.End,
            node.Depth,
            node.Position,
            node.Parent,
            node.Tree))
        .ToArrayAsync(cancellationToken);

    /// <summary>Captures the canonical structure of a fixture independently of the implementation under test.</summary>
    private static NodeState[] Snapshot(
        TreeNode[] nodes
    ) => nodes
        .Select(node => new NodeState(
            node.NodeId,
            node.Start,
            node.End,
            node.Depth,
            node.Position,
            node.Parent,
            node.Tree))
        .ToArray();

    /// <summary>Starts a caller transaction with the provider's supported hierarchy isolation level.</summary>
    /// <param name="context">The context whose caller transaction is started.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    private static Task<IDbContextTransaction> BeginCallerAsync(
        TreeContext context,
        CancellationToken cancellationToken
    ) => context.Database.BeginTransactionAsync(
        context.Database.IsSqlite()
            ? IsolationLevel.Serializable
            : IsolationLevel.ReadCommitted,
        cancellationToken);

    // WHY: Tests compare these values by record equality, so every member is compared state even where
    // no test reads it by name.
    // ReSharper disable NotAccessedPositionalProperty.Local
    /// <summary>Stores structure by value so rollback assertions compare every persisted coordinate and link.</summary>
    private sealed record NodeState(
        int Id,
        long Left,
        long Right,
        int Depth,
        long Position,
        int? Parent,
        int Scope
    );

    // ReSharper restore NotAccessedPositionalProperty.Local
}

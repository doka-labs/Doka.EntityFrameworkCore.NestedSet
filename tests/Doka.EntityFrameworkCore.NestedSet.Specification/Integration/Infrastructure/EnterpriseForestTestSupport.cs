namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Provides canonical forest setup shared by provider-independent and native plan specifications.</summary>
internal static class EnterpriseForestTestSupport
{
    /// <summary>Creates canonical adjacency and coordinates without measuring hierarchy insertion costs.</summary>
    internal static TreeNode[] CreateForest(
        int count,
        bool deep = false
    ) => Enumerable
        .Range(0, count)
        .Select(index => new TreeNode
        {
            NodeId = index + 1,
            Tree = 1,
            Parent = index == 0
                ? null
                : deep
                    ? index
                    : 1,
            Start = deep
                ? index + 1
                : index == 0
                    ? 1
                    : index * 2,
            End = deep
                ? count * 2 - index
                : index == 0
                    ? count * 2
                    : index * 2 + 1,
            Depth = deep
                ? index
                : index == 0
                    ? 0
                    : 1,
            Position = deep || index == 0
                ? 0
                : index - 1,
            Payload = new string('x', 4096),
        })
        .ToArray();

    /// <summary>Persists fixture data and releases setup-owned tracker entries before an observed operation.</summary>
    /// <param name="context">The context that runs the database work.</param>
    /// <param name="nodes">The nodes of the forest with their precomputed coordinates.</param>
    /// <param name="corrupt">Whether every row afterwards receives the same invalid interval and depth.</param>
    /// <param name="cancellationToken">The caller's token for cancellable fixture work.</param>
    internal static async Task SeedForestAsync(
        TreeContext context,
        TreeNode[] nodes,
        bool corrupt,
        CancellationToken cancellationToken
    )
    {
        await context.AddRangeAsync(nodes, cancellationToken);
        await context.SavePrecomputedHierarchyAsync(cancellationToken);
        context.ChangeTracker.Clear();

        if (corrupt)
        {
            await context
                .Set<TreeNode>()
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(node => node.Start, 1)
                        .SetProperty(node => node.End, 2)
                        .SetProperty(node => node.Depth, 0),
                    cancellationToken);
        }
    }
}

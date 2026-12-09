namespace Doka.EntityFrameworkCore.NestedSet.Features.ManagedSave;

internal sealed partial class NestedSetSaveGroup<TEntity, TKey, TTreeId, TScope>
    where TEntity : class
    where TKey : notnull
    where TTreeId : notnull
    where TScope : notnull
{
    /// <summary>Finds, for every move, the changed move that must run before it.</summary>
    /// <param name="plans">The locked move plans of every scope.</param>
    /// <returns>The index of each plan's prerequisite, or -1 when it has none.</returns>
    private int[] MoveDependencies(
        List<ParentMovePlan> plans
    )
    {
        var dependencies = new int[plans.Count];
        Array.Fill(dependencies, -1);
        foreach (var scopeGroup in plans
            .Select((plan, index) => (plan, index))
            .GroupBy(item => item.plan.Scope, _scopes.Comparer))
        {
            var trees = new Dictionary<TTreeId, ParentTreePlan>(_treeIdComparer);

            foreach (var item in scopeGroup)
            {
                if (!trees.TryGetValue(item.plan.Source.TreeId, out var sourceTree))
                {
                    sourceTree = new ParentTreePlan();
                    trees.Add(item.plan.Source.TreeId, sourceTree);
                }

                sourceTree.Sources.Add(item);

                if (!trees.TryGetValue(item.plan.Target.TreeId, out var targetTree))
                {
                    targetTree = new ParentTreePlan();
                    trees.Add(item.plan.Target.TreeId, targetTree);
                }

                targetTree.Targets.Add(item);
            }

            foreach (var tree in trees.Values)
            {
                LinkTreeDependencies(tree, dependencies);
            }
        }

        return dependencies;
    }

    /// <summary>Links each destination of one tree to the nearest changed source interval that contains it.</summary>
    /// <param name="tree">The sources and targets of one tree.</param>
    /// <param name="dependencies">Receives the prerequisite index of each target's plan.</param>
    private static void LinkTreeDependencies(
        ParentTreePlan tree,
        int[] dependencies
    )
    {
        // WHY: Cutting the original forest at changed nodes leaves fixed fragments. The nearest
        // changed ancestor containing a destination must move first; otherwise a valid final plan
        // can appear cyclic in an intermediate tree. Sorted interval sweeps bound planning cost.
        var sources = tree
            .Sources
            .OrderBy(item => item.plan.Source.Left)
            .ThenByDescending(item => item.plan.Source.Right)
            .ToArray();

        var targets = tree
            .Targets
            .OrderBy(item => item.plan.Target.Left)
            .ToArray();

        var stack = new Stack<(ParentMovePlan plan, int index)>();
        var nextSource = 0;

        foreach (var (plan, index) in targets)
        {
            while (nextSource < sources.Length
                && sources[nextSource].plan.Source.Left <= plan.Target.Left)
            {
                var candidate = sources[nextSource++];

                while (stack.TryPeek(out var enclosing)
                    && enclosing.plan.Source.Right < candidate.plan.Source.Left)
                {
                    stack.Pop();
                }

                stack.Push(candidate);
            }

            while (stack.TryPeek(out var enclosing)
                && enclosing.plan.Source.Right < plan.Target.Right)
            {
                stack.Pop();
            }

            if (stack.TryPeek(out var dependency))
            {
                dependencies[index] = dependency.index;
            }
        }
    }

    /// <summary>Orders the moves so that every prerequisite runs first, rejecting a cyclic request.</summary>
    /// <param name="plans">The locked move plans of every scope.</param>
    /// <param name="dependencies">The prerequisite index of each plan, or -1.</param>
    /// <returns>The requested changes in executable order.</returns>
    /// <exception cref="NestedSetException">The requested Parent changes form a cycle.</exception>
    private static ParentChange[] OrderByDependencies(
        List<ParentMovePlan> plans,
        int[] dependencies
    )
    {
        var states = new byte[plans.Count];
        var ordered = new List<ParentChange>(plans.Count);

        foreach (var start in Enumerable
            .Range(0, plans.Count)
            .OrderBy(index => plans[index].Source.Left))
        {
            var pending = new Stack<int>();
            var current = start;

            while (current >= 0
                && states[current] == 0)
            {
                states[current] = 1;
                pending.Push(current);
                current = dependencies[current];
            }

            if (current >= 0
                && states[current] == 1)
            {
                throw new NestedSetException(
                    NestedSetErrorCode.CycleDetected,
                    "The requested Parent changes create a hierarchy cycle.");
            }

            while (pending.TryPop(out var index))
            {
                states[index] = 2;
                ordered.Add(plans[index].Change);
            }
        }

        return ordered.ToArray();
    }
}

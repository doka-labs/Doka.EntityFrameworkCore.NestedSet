namespace Doka.EntityFrameworkCore.NestedSet.Tests.Sqlite;

public sealed partial class BulkStagingRetentionTests
{
    /// <summary>Imports a root whose shadow assignment fails; returns it with the error and restore result.</summary>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <param name="context">The context used for provider operations.</param>
    private static async Task<(StagingNode Input, Exception? Error, bool Restored)>
        ImportShadowWithoutRetainingInputAsync(
            ShadowStagingContext context,
            CancellationToken cancellationToken
        )
    {
        var input = new StagingNode
        {
            Id = 1,
            Left = 17,
            Right = 18,
            Version = 91,
        };

        var error = await Record.ExceptionAsync(() => context
            .NestedSet<StagingNode>()
            .ForScope(123)
            .InsertForestAsync(
                [new NestedSetTreeImport<StagingNode, Guid>(Guid.Empty, new NestedSetBranch<StagingNode>(input))],
                cancellationToken));

        return (input, error, input is { Id: 1, Left: 17, Right: 18, Version: 91 });
    }

    /// <summary>Rejects one shadow assignment while leaving rollback and comparison retries available.</summary>
    private static bool SameShadowScope(
        int left,
        int right
    )
    {
        if (left == 0
            && right == 123
            && Interlocked.Exchange(ref s_rejectShadowComparison, 0) != 0)
        {
            throw new InjectedCommandException();
        }

        return left == right;
    }

    /// <summary>Imports a root with owned payload and foreign entity; returns all three with the error.</summary>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <param name="context">The context used for provider operations.</param>
    /// <param name="existing">The existing tracked or stored entity used by the scenario.</param>
    private static async Task<(StagingNode Input, StagingPayload Payload, StagingForeign Foreign, Exception? Error)>
        ImportForeignWithoutRetainingInputAsync(
            StagingContext context,
            StagingForeign? existing,
            CancellationToken cancellationToken
        )
    {
        var foreign = existing ?? new StagingForeign { Id = 7 };
        var payload = new StagingPayload { Foreign = foreign };
        var input = new StagingNode
        {
            Id = 1,
            Payload = payload,
        };

        var error = await Record.ExceptionAsync(() => context
            .NestedSet<StagingNode>()
            .ForScope(1)
            .InsertForestAsync(
                [new NestedSetTreeImport<StagingNode, Guid>(Guid.Empty, new NestedSetBranch<StagingNode>(input))],
                cancellationToken));

        return (input, payload, foreign, error);
    }

    /// <summary>Imports one conflicting root and returns it with the error and restore result.</summary>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <param name="context">The context used for provider operations.</param>
    /// <param name="alternate">Whether the conflict uses an alternate key.</param>
    private static async Task<(StagingNode Input, Exception? Error, bool Restored)>
        ConflictingImportWithoutRetainingInputAsync(
            StagingContext context,
            bool alternate,
            CancellationToken cancellationToken
        )
    {
        var input = new StagingNode
        {
            Id = alternate
                ? 2
                : 1,
            Alias = alternate
                ? "existing"
                : "input",
            Scope = 9,
            ParentId = 999,
            Left = 17,
            Right = 18,
            Depth = 9,
            Position = 11,
            Version = 91,
        };

        var error = await Record.ExceptionAsync(() => context
            .NestedSet<StagingNode>()
            .ForScope(1)
            .InsertForestAsync(
                [new NestedSetTreeImport<StagingNode, Guid>(Guid.Empty, new NestedSetBranch<StagingNode>(input))],
                cancellationToken));

        var restored = input.Id
            == (alternate
                ? 2
                : 1)
            && input is { Scope: 9, ParentId: 999, Left: 17, Right: 18, Depth: 9, Position: 11, Version: 91 };

        return (input, error, restored);
    }

    /// <summary>Imports a root with optional owned payload; returns both with the error and restore result.</summary>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <param name="context">The context used for provider operations.</param>
    /// <param name="getter">Whether the fault originates from the mapped getter.</param>
    /// <param name="tracking">Whether rejected inputs are intentionally already tracked.</param>
    /// <param name="payload">The synthetic owned payload selected by the scenario.</param>
    private static async Task<(StagingNode Input, StagingPayload? Payload, Exception? Error, bool Restored)>
        ImportWithoutRetainingInputAsync(
            StagingContext context,
            bool getter,
            bool tracking,
            bool payload,
            CancellationToken cancellationToken
        )
    {
        var input = new StagingNode
        {
            Id = 1,
            Scope = 9,
            ParentId = 999,
            Left = 17,
            Right = 18,
            Depth = 9,
            Position = 11,
            Version = 91,
            FailGetter = getter,
            FailSetter = !getter && !tracking,
            Payload = payload
                ? new StagingPayload { Label = "original" }
                : null,
        };

        var error = await Record.ExceptionAsync(() => context
            .NestedSet<StagingNode>()
            .ForScope(1)
            .InsertForestAsync(
                [new NestedSetTreeImport<StagingNode, Guid>(Guid.Empty, new NestedSetBranch<StagingNode>(input))],
                cancellationToken));

        var restored = input is { Scope: 9, ParentId: 999, Left: 17, Right: 18, Depth: 9, Position: 11, Version: 91 };

        return (input, input.Payload, error, restored);
    }
}

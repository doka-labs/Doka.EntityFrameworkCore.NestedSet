namespace Doka.EntityFrameworkCore.NestedSet.Tests.Sqlite;

public sealed partial class BulkIdentityRetentionTests
{
    /// <summary>Imports two roots and returns them with the error and whether their values were restored.</summary>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <param name="context">The context used for provider operations.</param>
    private static async Task<(ScalarNode First, ScalarNode Second, Exception? Error, bool Restored)>
        ImportTwoRootsAsync(
            IdentityContext context,
            CancellationToken cancellationToken
        )
    {
        var first = new ScalarNode
        {
            Id = 1,
            Left = 71,
            Right = 72,
        };

        var second = new ScalarNode
        {
            Id = 2,
            Left = 81,
            Right = 82,
        };

        var error = await Record.ExceptionAsync(() => context
            .NestedSet<ScalarNode>()
            .InsertForestAsync(
                [
                    new NestedSetTreeImport<ScalarNode, Guid>(Guid.Empty, new NestedSetBranch<ScalarNode>(first)),
                    new NestedSetTreeImport<ScalarNode, Guid>(Guid.NewGuid(), new NestedSetBranch<ScalarNode>(second)),
                ],
                cancellationToken));

        return (first, second, error,
            first.Id == 1 && second.Id == 2 && first is { Left: 71, Right: 72 } && second is { Left: 81, Right: 82 });
    }

    /// <summary>Imports one scalar root and returns it with the error and whether its values were restored.</summary>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <param name="context">The context used for provider operations.</param>
    /// <param name="generated">Whether store-generated key values are expected.</param>
    private static async Task<(ScalarNode Input, Exception? Error, bool Restored)> ImportScalarAsync(
        IdentityContext context,
        bool generated,
        CancellationToken cancellationToken
    )
    {
        var node = new ScalarNode
        {
            Id = generated
                ? 0
                : 3,
            Left = 71,
            Right = 72,
        };

        var error = await Record.ExceptionAsync(() => context
            .NestedSet<ScalarNode>()
            .InsertForestAsync(
                [new NestedSetTreeImport<ScalarNode, Guid>(Guid.Empty, new NestedSetBranch<ScalarNode>(node))],
                cancellationToken));

        return (node, error, node.Id
            == (generated
                ? 0
                : 3)
            && node is { Left: 71, Right: 72 });
    }

    /// <summary>Imports the configured mutable representation and returns its root and owned payload.</summary>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <param name="context">The context used for provider operations.</param>
    /// <param name="binary">Whether the scenario uses binary identity values.</param>
    private static async Task<(object Input, IdentityPayload Payload, Exception? Error, bool Restored)>
        ImportMutableAsync(
            DbContext context,
            bool binary,
            CancellationToken cancellationToken
        )
    {
        var payload = new IdentityPayload();

        if (binary)
        {
            var node = new BinaryNode
            {
                Id = [3],
                Scope = [8],
                Left = 71,
                Right = 72,
                Payload = payload,
            };

            var error = await Record.ExceptionAsync(() => context
                .NestedSet<BinaryNode>()
                .ForScope<byte[]>([1])
                .InsertForestAsync(
                    [new NestedSetTreeImport<BinaryNode, Guid>(Guid.Empty, new NestedSetBranch<BinaryNode>(node))],
                    cancellationToken));

            return (node, payload, error,
                node.Id.SequenceEqual(new byte[] { 3 })
                && node.Scope.SequenceEqual(new byte[] { 8 })
                && node is { Left: 71, Right: 72 });
        }

        var mutable = new MutableNode
        {
            Id = new MutableIdentity("node"),
            Scope = new MutableIdentity("original"),
            Left = 71,
            Right = 72,
            Payload = payload,
        };

        var failure = await Record.ExceptionAsync(() => context
            .NestedSet<MutableNode>()
            .ForScope(new MutableIdentity("scope"))
            .InsertForestAsync(
                [new NestedSetTreeImport<MutableNode, Guid>(Guid.Empty, new NestedSetBranch<MutableNode>(mutable))],
                cancellationToken));

        return (mutable, payload, failure,
            mutable.Id.Value == "node" && mutable.Scope.Value == "original" && mutable is { Left: 71, Right: 72 });
    }
}

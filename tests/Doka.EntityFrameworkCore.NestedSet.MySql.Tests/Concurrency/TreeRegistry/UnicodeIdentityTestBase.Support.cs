using System.Globalization;

namespace Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

public abstract partial class UnicodeIdentityTestBase
{
    /// <summary>
    /// Derives the exact supplementary, neighboring and ordinary identities of one round-trip case.
    /// </summary>
    /// <param name="binary">Whether the identity is stored through the byte-backed converter.</param>
    /// <param name="identity">Creates the model identity from its provider text.</param>
    /// <param name="role">The identity role receiving the supplementary value.</param>
    /// <returns>The case-owned node identifiers and the identities of both trees.</returns>
    private static RoundTripIdentities<TIdentity> ArrangeRoundTripIdentities<TIdentity>(
        bool binary,
        Func<string, TIdentity> identity,
        string role
    )
        where TIdentity : notnull
    {
        var firstId = Interlocked.Add(ref s_nextNode, 3);
        var exact = binary
            ? string.Concat(Enumerable.Repeat("\U0001F600", 12))
            : Supplementary('a');

        var neighbor = (binary
                ? "\U0001F600"
                : "a")
            + string.Concat(Enumerable.Repeat("\U0001F600", 10))
            + "\U0001F601";

        var ordinary = firstId.ToString("x8", CultureInfo.InvariantCulture);

        return new RoundTripIdentities<TIdentity>(
            firstId,
            binary,
            exact,
            neighbor,
            ordinary,
            identity(
                role == "Scope"
                    ? exact
                    : ordinary),
            identity(
                role == "TreeId"
                    ? exact
                    : ordinary),
            identity(
                role == "Scope"
                    ? neighbor
                    : ordinary),
            identity(
                role == "TreeId"
                    ? neighbor
                    : ordinary));
    }

    /// <summary>
    /// Asserts both persisted trees, their native stored values and their native character and byte lengths.
    /// </summary>
    /// <param name="context">The context whose saved rows are read.</param>
    /// <param name="identities">The identities and node identifiers of the round-trip case.</param>
    /// <param name="role">The identity role that received the supplementary value.</param>
    /// <param name="cancellationToken">Cancels the read-only verification queries.</param>
    private async Task AssertRoundTripAsync<TIdentity>(
        DbContext context,
        RoundTripIdentities<TIdentity> identities,
        string role,
        CancellationToken cancellationToken
    )
        where TIdentity : notnull
    {
        var hierarchy = context.NestedSet<UnicodeIdentityNode<TIdentity>>();
        var rows = await hierarchy
            .ForScope(identities.Scope)
            .InTree(identities.TreeId)
            .Nodes
            .ToArrayAsync(cancellationToken);

        var otherRows = await hierarchy
            .ForScope(identities.OtherScope)
            .InTree(identities.OtherTreeId)
            .Nodes
            .ToArrayAsync(cancellationToken);

        Assert.Equal(new[] { identities.FirstId, identities.FirstId + 1 }, rows.Select(node => node.Id));
        Assert.Equal(
            identities.FirstId + 2,
            Assert.Single(otherRows)
                .Id);

        Assert.All(
            rows,
            node =>
            {
                Assert.Equal(identities.Scope, node.Scope);
                Assert.Equal(identities.TreeId, node.TreeId);
            });

        Assert.Equal("Updated", rows[0].Name);
        Assert.Equal(identities.FirstId, rows[1].ParentId);
        Assert.Equal((1L, 4L, 0, 0L), (rows[0].Left, rows[0].Right, rows[0].Depth, rows[0].Position));
        Assert.Equal((2L, 3L, 1, 0L), (rows[1].Left, rows[1].Right, rows[1].Depth, rows[1].Position));
        Assert.True(
            (await hierarchy
                .ForScope(identities.Scope)
                .InTree(identities.TreeId)
                .ValidateAsync(NestedSetValidationLevel.Full, cancellationToken)).IsValid);

        var native = await ReadNativeAsync(context, identities.FirstId, true, cancellationToken: cancellationToken);
        var nativeOther = await ReadNativeAsync(
            context,
            identities.FirstId + 2,
            true,
            cancellationToken: cancellationToken);

        Assert.Equal(
            role == "Scope"
                ? identities.Exact
                : identities.Ordinary,
            native.Scope);

        Assert.Equal(
            role == "TreeId"
                ? identities.Exact
                : identities.Ordinary,
            native.TreeId);

        Assert.Equal(
            role == "Scope"
                ? identities.Neighbor
                : identities.Ordinary,
            nativeOther.Scope);

        Assert.Equal(
            role == "TreeId"
                ? identities.Neighbor
                : identities.Ordinary,
            nativeOther.TreeId);

        Assert.Equal(
            12,
            role == "Scope"
                ? native.ScopeCharacters
                : native.TreeCharacters);

        Assert.Equal(
            identities.Binary
                ? 48
                : 45,
            role == "Scope"
                ? native.ScopeBytes
                : native.TreeBytes);

        Assert.Equal(
            identities.Binary
                ? 24
                : 23,
            identities.Exact.Length);

        WriteNative(
            context.GetType()
                .Name,
            role,
            native);
    }

    /// <summary>Places one invalid provider text in the rejected role and an ordinary value in the other.</summary>
    /// <param name="identity">Creates the model identity from its provider text.</param>
    /// <param name="role">The identity role receiving the invalid value.</param>
    /// <param name="invalid">The overflowing or malformed provider text.</param>
    /// <returns>The complete Scope and TreeId of the rejected insertion.</returns>
    private static (TIdentity Scope, TIdentity TreeId) ArrangeRejectedIdentity<TIdentity>(
        Func<string, TIdentity> identity,
        string role,
        string invalid
    )
    {
        var ordinary = Interlocked
            .Increment(ref s_nextNode)
            .ToString("x8", CultureInfo.InvariantCulture);

        return (identity(
            role == "Scope"
                ? invalid
                : ordinary), identity(
            role == "TreeId"
                ? invalid
                : ordinary));
    }

    /// <summary>
    /// Asserts that a rejected identity named its role and reached neither a command nor the registry.
    /// </summary>
    /// <param name="context">The context whose registry rows are counted.</param>
    /// <param name="entity">The mapped entity used for the registry lookup.</param>
    /// <param name="rejection">The recorded failure and the state captured before the insertion.</param>
    /// <param name="cancellationToken">Cancels the read-only registry count.</param>
    private static async Task AssertRejectedBeforeNativeCommandsAsync<TIdentity>(
        DbContext context,
        IEntityType entity,
        RejectedIdentityInsert<TIdentity> rejection,
        CancellationToken cancellationToken
    )
        where TIdentity : notnull
    {
        Assert.Equal(
            rejection.Role,
            Assert.IsType<ArgumentException>(rejection.Failure)
                .ParamName);

        Assert.Equal(0, rejection.Probe.CommandCount);
        Assert.Equal(
            EntityState.Detached,
            context.Entry(rejection.Node)
                .State);

        Assert.Equal(
            rejection.RegistryRowsBefore,
            await RegistryCountAsync(context, entity, cancellationToken: cancellationToken));

        Assert.Equal("Initial", rejection.Node.Name);
        Assert.Equal(default, rejection.Node.TreeId);
        Assert.Equal(default, rejection.Node.Scope);
    }

    /// <summary>Counts actual persisted lifecycle rows independently of a failed payload operation.</summary>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <param name="context">The context used for provider operations.</param>
    /// <param name="entity">The mapped entity used for the catalog lookup.</param>
    private static Task<int> RegistryCountAsync(
        DbContext context,
        IEntityType entity,
        CancellationToken cancellationToken
    ) => context
        .Set<NestedSetTreeRegistry>(
            NestedSetTreeRegistryMapping.For(entity)
                .Registry.Name)
        .CountAsync(cancellationToken);

    /// <summary>Reads actual stored values with native character and byte functions rather than CLR length.</summary>
    /// <param name="cancellationToken">Cancels this operation without interrupting resource cleanup.</param>
    /// <param name="context">The context used for provider operations.</param>
    /// <param name="nodeId">The synthetic node identifier.</param>
    /// <param name="scoped">Whether the hierarchy uses a scope.</param>
    private static Task<UnicodeIdentityLengthRow> ReadNativeAsync(
        DbContext context,
        int nodeId,
        bool scoped,
        CancellationToken cancellationToken
    )
    {
        // WHY: These table identifiers are fixed test model names. CAST decodes the explicit UTF-8 byte converter
        // for the character probe; OCTET_LENGTH still measures the unmodified stored column representation.
        var scope = scoped
            ? "CAST(`Scope` AS CHAR CHARACTER SET utf8mb4)"
            : "''";

        var scopeBytes = scoped
            ? "OCTET_LENGTH(`Scope`)"
            : "0";

        var treeId = "CAST(`TreeId` AS CHAR CHARACTER SET utf8mb4)";
        var statement = $"SELECT {scope} AS Scope, {treeId} AS TreeId, "
            + $"CHAR_LENGTH({scope}) AS ScopeCharacters, {scopeBytes} AS ScopeBytes, "
            + $"CHAR_LENGTH({treeId}) AS TreeCharacters, OCTET_LENGTH(`TreeId`) AS TreeBytes "
            + $"FROM `{context.GetType().Name}` WHERE `Id` = {{0}}";

        return context
            .Database
            .SqlQueryRaw<UnicodeIdentityLengthRow>(statement, nodeId)
            .SingleAsync(cancellationToken);
    }

    /// <summary>Retains independently measured native units in the test result evidence.</summary>
    private void WriteNative(
        string shape,
        string role,
        UnicodeIdentityLengthRow row
    ) => _output.WriteLine(
        $"Engine={Engine}; shape={shape}; role={role}; "
        + $"Scope CHAR_LENGTH={row.ScopeCharacters}, OCTET_LENGTH={row.ScopeBytes}; "
        + $"TreeId CHAR_LENGTH={row.TreeCharacters}, OCTET_LENGTH={row.TreeBytes}.");

    /// <summary>Creates exactly twelve Unicode scalar values occupying twenty-three UTF-16 code units.</summary>
    private static string Supplementary(
        char prefix
    ) => prefix + string.Concat(Enumerable.Repeat("\U0001F600", 11));

    /// <summary>
    /// Separates scalar overflow from lone high and low surrogate errors without source encoding ambiguity.
    /// </summary>
    private static string InvalidText(
        string shape
    ) => shape switch
    {
        "overflow" => Supplementary('o') + "x",
        "high" => "a\uD800",
        "low" => "a\uDC00",
        _ => throw new ArgumentOutOfRangeException(nameof(shape)),
    };

    /// <summary>Holds the node identifiers and identities of one supplementary round-trip case.</summary>
    /// <param name="FirstId">The root identifier; the child and the neighboring root follow it.</param>
    /// <param name="Binary">Whether the identity is stored through the byte-backed converter.</param>
    /// <param name="Exact">The supplementary provider text at the full native bound.</param>
    /// <param name="Neighbor">The neighboring supplementary provider text of the other tree.</param>
    /// <param name="Ordinary">The ordinary provider text of the role without the supplementary value.</param>
    /// <param name="Scope">The Scope of the supplementary tree.</param>
    /// <param name="TreeId">The TreeId of the supplementary tree.</param>
    /// <param name="OtherScope">The Scope of the neighboring tree.</param>
    /// <param name="OtherTreeId">The TreeId of the neighboring tree.</param>
    private sealed record RoundTripIdentities<TIdentity>(
        int FirstId,
        bool Binary,
        string Exact,
        string Neighbor,
        string Ordinary,
        TIdentity Scope,
        TIdentity TreeId,
        TIdentity OtherScope,
        TIdentity OtherTreeId
    );

    /// <summary>Holds the outcome of one rejected insertion and the state captured before it.</summary>
    /// <param name="Failure">The exception recorded from the insertion.</param>
    /// <param name="Role">The identity role expected in the exception.</param>
    /// <param name="Probe">The command probe reset immediately before the insertion.</param>
    /// <param name="Node">The node passed to the rejected insertion.</param>
    /// <param name="RegistryRowsBefore">The number of registry rows before the insertion.</param>
    private sealed record RejectedIdentityInsert<TIdentity>(
        Exception? Failure,
        string Role,
        UnicodeIdentityCommandProbe Probe,
        UnicodeIdentityNode<TIdentity> Node,
        int RegistryRowsBefore
    )
        where TIdentity : notnull;
}

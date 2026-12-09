using Microsoft.EntityFrameworkCore.Update;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SaveChangesTests
{
    /// <summary>Prepared future composite relationships whose live ordinary FK stays unchanged are imported.</summary>
    /// <param name="shape">Whether the import is a subtree or a forest.</param>
    /// <param name="nodes">The number of imported nodes.</param>
    [Theory]
    [InlineData("subtree", 65)]
    [InlineData("forest", 130)]
    public async Task InsertPreparedOwnerImportAsync_UnchangedFuturePayloadProof_ImportsEveryWave(
        string shape,
        int nodes
    )
    {
        // Arrange
        await using var database = await CreateNavigationDatabaseAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        await SeedPreparedNavigationDestinationAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        await SeedPayloadOwnersAsync(
            database,
            assigned: false,
            cancellationToken: TestContext.Current.CancellationToken);

        var callback = new SaveBoundaryCallback();
        var probe = new NavigationWriteProbe();
        await using var context = await CreateNavigationContextAsync(
            database,
            wrapped: true,
            cancellationToken: TestContext.Current.CancellationToken,
            callback,
            probe);

        var proof = await ArrangePreparedOwnerPayloadProofAsync(
            context,
            callback,
            probe,
            nodes,
            changeFuturePayload: false,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await InsertPreparedOwnerImportAsync(context, shape, proof.Graph.Inputs, CancellationToken.None);
        callback.OnSaving = null;
        proof.Graph.NoteValue.CurrentValue = "following payload";
        await context.SaveChangesAsync(CancellationToken.None);
        var storedAfter = await ReadPreparedOwnerStoreAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        var storedOwners = await ReadImportedPayloadOwnersAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        AssertPreparedOwnerCallback(proof);
        Assert.Equal(4 + nodes, storedAfter.Nodes.Length);
        Assert.Equal(nodes, storedOwners.Length);
        Assert.All(storedOwners, owner => Assert.Equal(1, owner));
        Assert.Equal("following payload", storedAfter.Note);
        AssertPreparedOwnerInputsDetached(context, proof.Graph.Inputs, storedAfter);
    }

    /// <summary>A future composite relationship whose live ordinary FK changed rejects every guarded wave.</summary>
    /// <param name="shape">Whether the import is a subtree or a forest.</param>
    /// <param name="nodes">The number of imported nodes.</param>
    [Theory]
    [InlineData("subtree", 65)]
    [InlineData("forest", 130)]
    public async Task InsertPreparedOwnerImportAsync_ChangedFuturePayloadProof_IsRejectedAndRestored(
        string shape,
        int nodes
    )
    {
        // Arrange
        await using var database = await CreateNavigationDatabaseAsync(
            cancellationToken: TestContext.Current.CancellationToken);

        await SeedPreparedNavigationDestinationAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        await SeedPayloadOwnersAsync(
            database,
            assigned: false,
            cancellationToken: TestContext.Current.CancellationToken);

        var callback = new SaveBoundaryCallback();
        var probe = new NavigationWriteProbe();
        await using var context = await CreateNavigationContextAsync(
            database,
            wrapped: true,
            cancellationToken: TestContext.Current.CancellationToken,
            callback,
            probe);

        var proof = await ArrangePreparedOwnerPayloadProofAsync(
            context,
            callback,
            probe,
            nodes,
            changeFuturePayload: true,
            cancellationToken: TestContext.Current.CancellationToken);

        var storedBefore = await ReadPreparedOwnerStoreAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        // Act
        var error = await Record.ExceptionAsync(()
            => InsertPreparedOwnerImportAsync(context, shape, proof.Graph.Inputs, CancellationToken.None));

        var after = CapturePlannedParentState(context);
        var inputAfter = CapturePreparedOwnerInputs(proof.Graph.Inputs);
        var storedAfter = await ReadPreparedOwnerStoreAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        var storedOwners = await ReadImportedPayloadOwnersAsync(
            database,
            cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        AssertPreparedOwnerCallback(proof);
        Assert.Equal(
            NestedSetErrorCode.InvalidContext,
            Assert.IsType<NestedSetException>(error)
                .Code);

        Assert.Equal(proof.Observation.WritesAtCallback, probe.Writes);
        AssertPlannedParentState(proof.Before, after);
        Assert.Equal(proof.ExpectedInputs, inputAfter);
        Assert.All(proof.Graph.Inputs, input => Assert.Empty(input.Children));
        Assert.Equal(2, proof.Future.PayloadOwnerId);
        Assert.Equal(storedBefore.Nodes, storedAfter.Nodes);
        Assert.Equal(storedBefore.Note, storedAfter.Note);
        Assert.Empty(storedOwners);
        AssertPreparedOwnerInputsDetached(context, proof.Graph.Inputs, storedAfter);
    }

    /// <summary>
    /// Assigns every prepared input to payload owner 1 and observes the first save callback, which optionally
    /// changes the last input's live FK.
    /// </summary>
    /// <param name="context">The context of the import.</param>
    /// <param name="callback">The save callback of the import.</param>
    /// <param name="probe">The write probe of the import.</param>
    /// <param name="nodes">The number of imported nodes.</param>
    /// <param name="changeFuturePayload">Whether the callback changes the last input's live FK.</param>
    /// <param name="cancellationToken">The caller's token for setup work.</param>
    /// <returns>The prepared graph, its owner collection and the callback observation.</returns>
    private static async Task<PreparedOwnerPayloadProof> ArrangePreparedOwnerPayloadProofAsync(
        DbContext context,
        SaveBoundaryCallback callback,
        NavigationWriteProbe probe,
        int nodes,
        bool changeFuturePayload,
        CancellationToken cancellationToken
    )
    {
        var graph = await PrepareOwnerImportAsync(context, nodes, cancellationToken: cancellationToken);
        var payloadOwner = await context
            .Set<NavigationPayloadOwner>()
            .Include(owner => owner.Nodes)
            .SingleAsync(owner => owner.Scope == graph.Owner.Id && owner.Id == 1, cancellationToken);

        foreach (var input in graph.Inputs)
        {
            input.PayloadOwnerId = payloadOwner.Id;
        }

        payloadOwner.Nodes.AddRange(graph.Inputs);
        var members = payloadOwner.Nodes.ToArray();
        var future = graph.Inputs[^1];
        var before = CapturePlannedParentState(context);
        var expectedInputs = CapturePreparedOwnerInputs(graph.Inputs);

        if (changeFuturePayload)
        {
            // WHY: Ordinary caller payload is preserved on rollback; only library-staged structure is restored.
            expectedInputs[^1] = expectedInputs[^1] with { PayloadOwnerId = 2 };
        }

        var observation = new PreparedOwnerCallbackObservation();
        callback.OnSaving = current =>
        {
            observation.Callbacks++;

            if (observation.Callbacks != 1)
            {
                return;
            }

            observation.ActiveAtCallback = current
                .GetService<IUpdateAdapterFactory>()
                .Create()
                .Entries
                .Count(entry => entry.EntityType.ClrType == typeof(NavigationNode));

            observation.WritesAtCallback = probe.Writes;

            if (changeFuturePayload)
            {
                // WHY: Identical owner references/count do not prove that a detached future FK still matches it.
                future.PayloadOwnerId = 2;
            }

            observation.MembersUnchanged = members.SequenceEqual(
                payloadOwner.Nodes,
                ReferenceEqualityComparer.Instance);
        };

        return new PreparedOwnerPayloadProof(
            graph,
            payloadOwner,
            payloadOwner.Nodes,
            members,
            future,
            before,
            expectedInputs,
            observation);
    }

    /// <summary>Reads the payload owners of every imported node.</summary>
    /// <param name="database">The isolated database owned by the test.</param>
    /// <param name="cancellationToken">The caller's token for the read.</param>
    /// <returns>The payload owner of each persisted imported node.</returns>
    private static async Task<int?[]> ReadImportedPayloadOwnersAsync(
        TestDatabase database,
        CancellationToken cancellationToken
    )
    {
        await using var verification = await CreateNavigationContextAsync(
            database,
            wrapped: true,
            cancellationToken: cancellationToken);

        return await verification
            .Set<NavigationNode>()
            .Where(node => node.Id >= 1000)
            .Select(node => node.PayloadOwnerId)
            .ToArrayAsync(cancellationToken);
    }

    /// <summary>Asserts that the first wave's callback saw every member and an unchanged owner collection.</summary>
    /// <param name="proof">The arranged import and its callback observation.</param>
    private static void AssertPreparedOwnerCallback(
        PreparedOwnerPayloadProof proof
    )
    {
        Assert.Equal(64, proof.Observation.ActiveAtCallback);
        Assert.True(proof.Observation.MembersUnchanged);
        Assert.Same(proof.Collection, proof.PayloadOwner.Nodes);
        Assert.Equal(proof.Members, proof.PayloadOwner.Nodes, ReferenceEqualityComparer.Instance);
    }

    /// <summary>Asserts detached inputs, a valid persisted tree and the restored detection setting.</summary>
    /// <param name="context">The context of the import.</param>
    /// <param name="inputs">The prepared inputs.</param>
    /// <param name="storedAfter">The persisted state after the import.</param>
    private static void AssertPreparedOwnerInputsDetached(
        DbContext context,
        NavigationNode[] inputs,

        // WHY: This Assert helper reads the parameter only inside assertions, which is its whole purpose.
        // ReSharper disable once ParameterOnlyUsedForPreconditionCheck.Local
        PreparedOwnerStoreState storedAfter
    )
    {
        Assert.Equal(0, storedAfter.Issues);
        Assert.All(
            inputs,
            input => Assert.Equal(
                EntityState.Detached,
                context.Entry(input)
                    .State));

        Assert.False(context.ChangeTracker.AutoDetectChangesEnabled);
    }

    /// <summary>Holds what the first save callback of a prepared owner import observed.</summary>
    private sealed class PreparedOwnerCallbackObservation
    {
        /// <summary>Gets or sets the number of save callbacks.</summary>
        internal int Callbacks { get; set; }

        /// <summary>Gets or sets the number of active node entries at the first callback.</summary>
        internal int? ActiveAtCallback { get; set; }

        /// <summary>Gets or sets the number of writes at the first callback.</summary>
        internal int? WritesAtCallback { get; set; }

        /// <summary>
        /// Gets or sets whether the owner collection still held the same members at the first callback.
        /// </summary>
        internal bool? MembersUnchanged { get; set; }
    }

    /// <summary>Holds a prepared owner import, its payload owner collection and the callback observation.</summary>
    /// <param name="Graph">The prepared import graph.</param>
    /// <param name="PayloadOwner">The tracked payload owner of every input.</param>
    /// <param name="Collection">The owner's collection instance before the import.</param>
    /// <param name="Members">The owner's members before the import.</param>
    /// <param name="Future">The last input, whose live FK the callback may change.</param>
    /// <param name="Before">The planned parent state before the import.</param>
    /// <param name="ExpectedInputs">The input state the rollback must restore.</param>
    /// <param name="Observation">The first save callback's observation.</param>
    private sealed record PreparedOwnerPayloadProof(
        PreparedOwnerGraph Graph,
        NavigationPayloadOwner PayloadOwner,
        List<NavigationNode> Collection,
        NavigationNode[] Members,
        NavigationNode Future,
        PlannedEntryState[] Before,
        PreparedOwnerInputState[] ExpectedInputs,
        PreparedOwnerCallbackObservation Observation
    );
}

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Checks application callbacks that inspect the tracker after a managed insertion.</summary>
public abstract partial class ManagedSaveCallbackTests : ProviderTest
{
    private readonly RelationalFixture _fixture;

    /// <summary>Uses the relational fixture's isolated database for each callback scenario.</summary>
    protected ManagedSaveCallbackTests(
        IProviderFixture<RelationalFixture> fixture
    ) : base(fixture)
    {
        _fixture = fixture.Value;
    }

    /// <summary>Post-save event and interceptor callbacks can inspect accepted inserted nodes.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task InsertForestAsync_PostSaveTrackerInspection_DoesNotRejectManagedInsert(
        bool bulk,
        bool interceptor
    )
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        var callback = new PostSaveInspector();
        await using var context = database.CreateContext(callback);
        var observed = 0;
        callback.OnSaved = current => observed = current
            .ChangeTracker
            .Entries<TreeNode>()
            .Count();

        if (!interceptor)
        {
            callback.OnSaved = null;

            // WHY: Only this context raises the event, during the test's awaited save, before the context is disposed.
            // ReSharper disable once AccessToDisposedClosure
            context.SavedChanges += (_, _) => observed = context
                .ChangeTracker
                .Entries<TreeNode>()
                .Count();
        }

        var root = new TreeNode { NodeId = 101 };
        var hierarchy = context
            .NestedSet<TreeNode>()
            .ForScope(1);

        // Act
        if (bulk)
        {
            await hierarchy.InsertForestAsync(
                [new NestedSetTreeImport<TreeNode, Guid>(Guid.Empty, new NestedSetBranch<TreeNode>(root))],
                CancellationToken.None);
        }
        else
        {
            await hierarchy.InsertRootAsync(root, Guid.Empty, CancellationToken.None);
        }

        // Assert
        Assert.Equal(1, observed);
        Assert.Equal(
            EntityState.Detached,
            context.Entry(root)
                .State);

        await using var verification = database.CreateContext();
        Assert.Equal(
            1,
            await verification
                .Set<TreeNode>()
                .CountAsync(CancellationToken.None));
    }

    /// <summary>Every supported provider routes saves through the nested-set persistence boundary.</summary>
    [Fact]
    public async Task GetService_PersistenceHook_IsInstalledForEveryProvider()
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var context = database.CreateContext();

        // Act
        var service = context.GetService<IDatabase>();

        // Assert
        Assert.IsType<NestedSetRelationalDatabase>(service);
    }

    /// <summary>A rollback after EF accepted callback writes restores their pending tracker state.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InsertForestAsync_RolledBackManagedInsert_RestoresAcceptedCallbackWrites(
        bool bulk
    )
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        var callback = new SaveBoundaryCallback();
        var failure = new PostSaveFailure();
        await using var context = database.CreateContext(callback, failure);
        var (changed, removed, audit) = await PrepareCallbackWritesAsync(
            database,
            context,
            callback,
            cancellationToken: TestContext.Current.CancellationToken);

        var root = new TreeNode { NodeId = 101 };
        var hierarchy = context
            .NestedSet<TreeNode>()
            .ForScope(1);

        // Act
        var error = await Record.ExceptionAsync(() => bulk
            ? hierarchy.InsertForestAsync(
                [new NestedSetTreeImport<TreeNode, Guid>(Guid.Empty, new NestedSetBranch<TreeNode>(root))],
                CancellationToken.None)
            : hierarchy.InsertRootAsync(root, Guid.Empty, CancellationToken.None));

        // Assert
        Assert.Same(failure.Error, error);
        Assert.Equal(
            EntityState.Detached,
            context.Entry(root)
                .State);

        var auditEntry = context.Entry(audit);
        Assert.Equal(EntityState.Added, auditEntry.State);
        Assert.True(
            auditEntry.Property(row => row.Id)
                .IsTemporary);

        Assert.NotEqual(
            0,
            auditEntry.Property(row => row.Id)
                .CurrentValue);

        Assert.Equal(0, audit.Id);

        var changedEntry = context.Entry(changed);
        Assert.Equal(EntityState.Modified, changedEntry.State);
        Assert.Equal(
            "stored",
            changedEntry.Property(row => row.Value)
                .OriginalValue);

        Assert.Equal("changed", changed.Value);
        Assert.Equal(
            EntityState.Deleted,
            context.Entry(removed)
                .State);

        await using var verification = database.CreateContext();
        Assert.Empty(
            await verification
                .Set<TreeNode>()
                .ToArrayAsync(CancellationToken.None));

        Assert.Empty(
            await verification
                .Set<GeneratedAuditRow>()
                .ToArrayAsync(CancellationToken.None));

        Assert.Equal(
            "stored",
            await verification
                .Set<UnrelatedRow>()
                .Where(row => row.Id == 701)
                .Select(row => row.Value)
                .SingleAsync(CancellationToken.None));

        Assert.True(
            await verification
                .Set<UnrelatedRow>()
                .AnyAsync(row => row.Id == 702, CancellationToken.None));
    }

    /// <summary>Added, modified, and deleted callback rows can be saved again after insertion rolls back.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChangesAsync_RolledBackCallback_WritesCanBeSavedAgain(
        bool bulk
    )
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        var callback = new SaveBoundaryCallback();
        var failure = new PostSaveFailure();
        await using var context = database.CreateContext(callback, failure);
        var (_, _, audit) = await PrepareCallbackWritesAsync(
            database,
            context,
            callback,
            cancellationToken: TestContext.Current.CancellationToken);

        var root = new TreeNode { NodeId = 101 };
        var hierarchy = context
            .NestedSet<TreeNode>()
            .ForScope(1);

        var error = await Record.ExceptionAsync(() => bulk
            ? hierarchy.InsertForestAsync(
                [new NestedSetTreeImport<TreeNode, Guid>(Guid.Empty, new NestedSetBranch<TreeNode>(root))],
                CancellationToken.None)
            : hierarchy.InsertRootAsync(root, Guid.Empty, CancellationToken.None));

        // WHY: The restored pending state must be persistable exactly like work from a failed ordinary save.
        callback.OnSaving = null;

        // Act
        await context.SaveChangesAsync(CancellationToken.None);

        // Assert
        Assert.Same(failure.Error, error);
        Assert.True(audit.Id > 0);
        await using var retried = database.CreateContext();
        Assert.Equal(
            "inserted",
            Assert.Single(
                    await retried
                        .Set<GeneratedAuditRow>()
                        .ToArrayAsync(CancellationToken.None))
                .Value);

        Assert.Empty(
            await retried
                .Set<TreeNode>()
                .ToArrayAsync(CancellationToken.None));

        Assert.Equal(
            "changed",
            await retried
                .Set<UnrelatedRow>()
                .Where(row => row.Id == 701)
                .Select(row => row.Value)
                .SingleAsync(CancellationToken.None));

        Assert.False(
            await retried
                .Set<UnrelatedRow>()
                .AnyAsync(row => row.Id == 702, CancellationToken.None));
    }

    /// <summary>A later bulk-batch failure restores every tree input and generated callback key.</summary>
    /// <param name="independentTrees">Whether both batches span distinct trees instead of one wide subtree.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InsertForestAsync_LaterBatchFailure_RestoresEarlierCallbackWrites(
        bool independentTrees
    )
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        var callback = new SaveBoundaryCallback();
        var failure = new PostSaveFailure { FailOnSave = 2 };
        await using var context = database.CreateContext(callback, failure);
        var audits = new List<GeneratedAuditRow>();
        callback.OnSaving = current =>
        {
            var audit = new GeneratedAuditRow { Value = $"batch-{audits.Count + 1}" };
            audits.Add(audit);

            // WHY: This synchronous SavingChanges callback must finish attaching the audit before it returns.
            // The configured identity generator does not query the database during Add.
            // ReSharper disable once MethodHasAsyncOverload
            current.Add(audit);
        };

        var children = Enumerable
            .Range(2, 64)
            .Select(id => new NestedSetBranch<TreeNode>(new TreeNode { NodeId = id }))
            .ToArray();

        var branch = new NestedSetBranch<TreeNode>(new TreeNode { NodeId = 1 }, children);
        var trees = independentTrees
            ? Enumerable
                .Range(1, 65)
                .Select(id => new NestedSetTreeImport<TreeNode, Guid>(
                    Guid.NewGuid(),
                    new NestedSetBranch<TreeNode>(new TreeNode { NodeId = id })))
                .ToArray()
            : [new NestedSetTreeImport<TreeNode, Guid>(Guid.Empty, branch)];

        var hierarchy = context
            .NestedSet<TreeNode>()
            .ForScope(1);

        // Act
        var error = await Record.ExceptionAsync(() => hierarchy.InsertForestAsync(trees, CancellationToken.None));

        // Assert
        Assert.Same(failure.Error, error);
        Assert.Equal(2, audits.Count);
        Assert.All(
            trees,
            tree =>
            {
                Assert.Equal(Guid.Empty, tree.Root.Entity.TreeId);
                Assert.Equal((0L, 0L), (tree.Root.Entity.Start, tree.Root.Entity.End));
                Assert.Equal(
                    EntityState.Detached,
                    context.Entry(tree.Root.Entity)
                        .State);
            });

        Assert.All(
            audits,
            audit =>
            {
                var entry = context.Entry(audit);

                Assert.Equal(0, audit.Id);
                Assert.Equal(EntityState.Added, entry.State);
                Assert.True(
                    entry.Property(row => row.Id)
                        .IsTemporary);

                Assert.NotEqual(
                    0,
                    entry.Property(row => row.Id)
                        .CurrentValue);
            });

        await using var verification = database.CreateContext();
        Assert.Empty(
            await verification
                .Set<TreeNode>()
                .ToArrayAsync(CancellationToken.None));

        Assert.Empty(
            await verification
                .Set<GeneratedAuditRow>()
                .ToArrayAsync(CancellationToken.None));
    }

    /// <summary>A save callback that suppresses persistence cannot report the planned insertion as saved.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InsertForestAsync_SuppressedManagedSave_RejectsInsertion(
        bool bulk
    )
    {
        // Arrange
        var database = await _fixture.ResetAsync(Engine, cancellationToken: TestContext.Current.CancellationToken);
        await using var context = database.CreateContext(new SuppressingSave());
        var root = new TreeNode { NodeId = 101 };
        var hierarchy = context
            .NestedSet<TreeNode>()
            .ForScope(1);

        // Act
        var error = await Record.ExceptionAsync(() => bulk
            ? hierarchy.InsertForestAsync(
                [new NestedSetTreeImport<TreeNode, Guid>(Guid.Empty, new NestedSetBranch<TreeNode>(root))],
                CancellationToken.None)
            : hierarchy.InsertRootAsync(root, Guid.Empty, CancellationToken.None));

        // Assert
        Assert.Equal(
            NestedSetErrorCode.InvalidContext,
            Assert.IsType<NestedSetException>(error)
                .Code);

        Assert.Equal(
            EntityState.Detached,
            context.Entry(root)
                .State);

        await using var verification = database.CreateContext();
        Assert.Empty(
            await verification
                .Set<TreeNode>()
                .ToArrayAsync(CancellationToken.None));
    }
}

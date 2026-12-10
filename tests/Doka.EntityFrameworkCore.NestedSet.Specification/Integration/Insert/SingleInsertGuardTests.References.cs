namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SingleInsertGuardTests
{
    /// <summary>A detached entry created for an untracked input is visible to the registration probe.</summary>
    [Fact]
    public async Task IsRegistered_DetachedEntryCreated_ReportsRegistration()
    {
        // Arrange
        await using var database = new ModelCompatibilityDatabase();
        await using var context = await database.CreateContextAsync<SingleIdentityContext>(
            Engine,
            static options => new SingleIdentityContext(options),
            cancellationToken: TestContext.Current.CancellationToken);

        var input = NewCustomInput(Guid.NewGuid());
        var before = ContextRegistrations.IsRegistered(context, input);

        // Act
        var state = context.Entry(input)
            .State;

        // Assert
        Assert.False(before);
        Assert.Equal(EntityState.Detached, state);
        Assert.True(ContextRegistrations.IsRegistered(context, input));
    }
}

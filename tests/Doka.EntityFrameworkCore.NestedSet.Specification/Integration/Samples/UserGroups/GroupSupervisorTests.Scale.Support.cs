using App = Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Arranges and asserts the server fan-in scenarios of the scale checks.</summary>
public abstract partial class GroupSupervisorTests
{
    /// <summary>Seeds the candidate fan-in and builds the role-free request of the selected origin.</summary>
    /// <param name="context">The actual sample context receiving the scenario and the population.</param>
    /// <param name="candidates">The number of qualifying people seeded on the selected origin.</param>
    /// <param name="cancellationToken">The caller's token for setup.</param>
    /// <returns>The scenario data and the request of the selected origin.</returns>
    private async Task<(App.SupervisorScenarioFixture Data, App.SupervisorRequest Request)> ArrangeFanInAsync(
        App.UserGroupContext context,
        int candidates,
        CancellationToken cancellationToken
    )
    {
        var data = await App.SupervisorScenarioData.CreateAsync(context, Guid.NewGuid(), cancellationToken);
        var candidateGroup = data.Groups[5];
        await SeedFanInAsync(context, data, candidates, cancellationToken: cancellationToken);
        var request = data.Request(App.SearchStart.IncludeSelf, candidateGroup) with
        {
            Roles = new App.NoRoleFilter(),
            Groups = new App.NthTypeGroupThenValidate(4, 1),
            Matches = [],
        };

        return (data, request);
    }

    /// <summary>Asserts a unique-selection status read in one command with bounded reader work.</summary>
    /// <param name="result">The resolution of the selected origin.</param>
    /// <param name="probe">The probe that observed the resolution.</param>
    /// <param name="context">The context that ran the resolution.</param>
    /// <param name="candidates">The number of qualifying people seeded on the selected origin.</param>
    private static void AssertUniqueFanIn(
        App.SupervisorResolutionBatch result,
        SupervisorCommandProbe probe,
        App.UserGroupContext context,
        int candidates
    )
    {
        var origin = Assert.Single(result.Origins);
        Assert.Equal(
            candidates switch
            {
                0 => App.SupervisorResolutionStatus.NotFound,
                1 => App.SupervisorResolutionStatus.Found,
                _ => App.SupervisorResolutionStatus.Ambiguous,
            },
            origin.Status);

        Assert.Single(probe.Commands);
        Assert.InRange(probe.ReaderAdvances, 0, 5);
        Assert.Equal(
            candidates == 1
                ? 1
                : 0,
            origin.Evidence.Count);

        Assert.Equal(0, probe.Entities);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    /// <summary>Asserts an all-selection read of every requested candidate in one command.</summary>
    /// <param name="result">The resolution of the selected origin.</param>
    /// <param name="probe">The probe that observed the resolution.</param>
    /// <param name="context">The context that ran the resolution.</param>
    /// <param name="candidates">The number of qualifying people seeded on the selected origin.</param>
    private static void AssertAllFanIn(
        App.SupervisorResolutionBatch result,
        SupervisorCommandProbe probe,
        App.UserGroupContext context,
        int candidates
    )
    {
        var origin = Assert.Single(result.Origins);
        Assert.Equal(
            candidates == 0
                ? App.SupervisorResolutionStatus.NotFound
                : App.SupervisorResolutionStatus.Found,
            origin.Status);

        Assert.Single(probe.Commands);

        // WHY: All keeps a separate source and origin marker even when actual evidence is present.
        Assert.InRange(probe.ReaderAdvances, candidates + 2, candidates + 3);
        Assert.Equal(candidates, origin.Evidence.Count);
        Assert.Equal(0, probe.Entities);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    /// <summary>Shares the original native fan-in setup without measuring facade insertion or seeding.</summary>
    /// <param name="cancellationToken">The caller's token for setup, queries and verification.</param>
    /// <param name="context">The actual sample context receiving the independent population.</param>
    /// <param name="data">The existing tenant, source user and source membership.</param>
    /// <param name="candidates">The number of new distinct people linked to the source membership's group.</param>
    /// <returns>The persisted people in independent fixture priority order.</returns>
    private async Task<IReadOnlyList<App.User>> SeedFanInAsync(
        App.UserGroupContext context,
        App.SupervisorScenarioFixture data,
        int candidates,
        CancellationToken cancellationToken
    )
    {
        var candidateGroup = data.Groups[5];
        var sourceId = data.Users[0];
        var rootTree = await context
            .Users
            .Where(user => user.TenantId == data.TenantId && user.Id == sourceId)
            .Select(user => EF.Property<Guid>(user, App.UserHierarchyProperties.TreeId))
            .SingleAsync(cancellationToken);

        await context
            .Users
            .Where(user => user.TenantId == data.TenantId && user.Id == sourceId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    user => EF.Property<long>(user, App.UserHierarchyProperties.Right),
                    candidates * 2L + 2),
                cancellationToken);

        var users = new List<App.User>(candidates);

        for (var index = 0; index < candidates; index++)
        {
            var user = new App.User
            {
                TenantId = data.TenantId,
                Name = $"Fan-in {index}",
                SupervisorId = sourceId,
                Depth = 1,
            };

            await context.Users.AddAsync(user, cancellationToken);
            context
                .Entry(user)
                .Property<Guid>(App.UserHierarchyProperties.TreeId)
                .CurrentValue = rootTree;

            context
                .Entry(user)
                .Property<long>(App.UserHierarchyProperties.Left)
                .CurrentValue = index * 2L + 2;

            context
                .Entry(user)
                .Property<long>(App.UserHierarchyProperties.Right)
                .CurrentValue = index * 2L + 3;

            context
                .Entry(user)
                .Property<long>(App.UserHierarchyProperties.NestedSetPosition)
                .CurrentValue = index;

            users.Add(user);
        }

        // WHY: A precomputed fixture avoids 10,000 individually measured facade inserts; the consumer remains the
        // actual sample query.
        await context.SavePrecomputedHierarchyAsync(cancellationToken);
        foreach (var user in users)
        {
            await context.UserGroupMemberships.AddAsync(
                new App.UserGroupMembership
                {
                    TenantId = data.TenantId,
                    UserId = user.Id,
                    UserGroupId = candidateGroup,
                    LeadershipPriority = 10,
                },
                cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
        context.ChangeTracker.Clear();
        await PrepareConsumerStatisticsAsync(context, cancellationToken: cancellationToken);

        return users;
    }

    /// <summary>
    /// Prepares the actual changed fixture tables outside measurement rather than racing background statistics.
    /// </summary>
    /// <param name="cancellationToken">The caller's token for setup, queries and verification.</param>
    /// <param name="context">The context for the freshly seeded consumer tables.</param>
    private async Task PrepareConsumerStatisticsAsync(
        App.UserGroupContext context,
        CancellationToken cancellationToken
    )
    {
        // WHY: Fresh bulk-seeded owner tables need the same explicit statistics preparation as the structural
        // capacity fixtures.
        await QueryPlanTestSupport.RefreshStatisticsAsync<App.UserGroup>(
            context,
            Engine,
            cancellationToken: cancellationToken);

        await QueryPlanTestSupport.RefreshStatisticsAsync<App.User>(
            context,
            Engine,
            cancellationToken: cancellationToken);

        await QueryPlanTestSupport.RefreshStatisticsAsync<App.UserGroupMembership>(
            context,
            Engine,
            cancellationToken: cancellationToken);

        await QueryPlanTestSupport.RefreshStatisticsAsync<App.MembershipRole>(
            context,
            Engine,
            cancellationToken: cancellationToken);

        await QueryPlanTestSupport.RefreshStatisticsAsync<App.MembershipMetadata>(
            context,
            Engine,
            cancellationToken: cancellationToken);

        await QueryPlanTestSupport.RefreshStatisticsAsync<App.UserMetadata>(
            context,
            Engine,
            cancellationToken: cancellationToken);

        await QueryPlanTestSupport.RefreshStatisticsAsync<App.GroupRelationPeriod>(
            context,
            Engine,
            cancellationToken: cancellationToken);
    }
}

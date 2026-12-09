namespace Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

/// <summary>Keeps the explicitly named groups created for one independent scenario together.</summary>
/// <param name="Organization">The root supplying organization-wide grants.</param>
/// <param name="Engineering">The engineering branch.</param>
/// <param name="Platform">The nested platform branch.</param>
/// <param name="ApiTeam">The leaf with its own persistent role assignment.</param>
/// <param name="Finance">The target branch used to demonstrate changed inheritance.</param>
internal sealed record GroupHierarchy(
    UserGroup Organization,
    UserGroup Engineering,
    UserGroup Platform,
    UserGroup ApiTeam,
    UserGroup Finance
);

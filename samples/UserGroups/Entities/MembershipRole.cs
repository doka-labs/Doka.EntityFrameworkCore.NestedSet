namespace Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

/// <summary>Grants a role to one exact tenant-owned group membership.</summary>
public sealed class MembershipRole
{
    /// <summary>Gets the authorized tenant identity.</summary>
    public Guid TenantId { get; init; }

    /// <summary>Gets the member identity.</summary>
    public int UserId { get; init; }

    /// <summary>Gets the group identity.</summary>
    public int UserGroupId { get; init; }

    /// <summary>Gets the locally granted role.</summary>
    public Guid RoleId { get; init; }

    /// <summary>Gets whether this grant is authorized for the current sample view.</summary>
    public bool Visible { get; init; } = true;

    /// <summary>Gets the inclusive first valid day, if constrained.</summary>
    public DateOnly? FromDate { get; init; }

    /// <summary>Gets the inclusive last valid day, if constrained.</summary>
    public DateOnly? ToDate { get; init; }
}

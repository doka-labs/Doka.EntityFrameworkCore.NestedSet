namespace Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

/// <summary>Associates one user with one group in the same tenant.</summary>
public sealed class UserGroupMembership
{
    /// <summary>Gets or sets the business leadership priority; a smaller value wins.</summary>
    public int LeadershipPriority { get; set; }

    /// <summary>Gets whether this exact membership is visible.</summary>
    public bool Visible { get; init; } = true;

    /// <summary>Gets the inclusive first valid day, if constrained.</summary>
    public DateOnly? FromDate { get; init; }

    /// <summary>Gets the inclusive last valid day, if constrained.</summary>
    public DateOnly? ToDate { get; init; }

    /// <summary>Gets the tenant shared by both relationship endpoints.</summary>
    public Guid TenantId { get; init; }

    /// <summary>Gets the member's user key.</summary>
    public int UserId { get; init; }

    /// <summary>Gets the assigned group key.</summary>
    public int UserGroupId { get; init; }
}

namespace Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

/// <summary>Grants a tenant-wide role to one user without replacing group membership.</summary>
public sealed class UserRole
{
    /// <summary>Gets the authorized tenant identity.</summary>
    public Guid TenantId { get; init; }

    /// <summary>Gets the user identity.</summary>
    public int UserId { get; init; }

    /// <summary>Gets the granted role.</summary>
    public Guid RoleId { get; init; }

    /// <summary>Gets whether this grant is visible.</summary>
    public bool Visible { get; init; } = true;

    /// <summary>Gets the inclusive first valid day.</summary>
    public DateOnly? FromDate { get; init; }

    /// <summary>Gets the inclusive last valid day.</summary>
    public DateOnly? ToDate { get; init; }
}

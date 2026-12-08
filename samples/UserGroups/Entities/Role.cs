namespace Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

/// <summary>Defines a tenant-owned set of application privileges.</summary>
public sealed class Role
{
    /// <summary>Gets whether this role definition is visible.</summary>
    public bool Visible { get; init; } = true;

    /// <summary>Gets the role key assigned by the application.</summary>
    public Guid Id { get; init; }

    /// <summary>Gets the tenant owning this role.</summary>
    public Guid TenantId { get; init; }

    /// <summary>Gets the displayed role name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets or sets the UTC payload timestamp maintained by the application's save customization.</summary>
    public DateTime UpdatedAtUtc { get; set; }
}

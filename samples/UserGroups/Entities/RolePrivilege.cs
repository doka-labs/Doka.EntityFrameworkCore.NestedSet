namespace Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

/// <summary>Grants a permission through a role owned by the same tenant.</summary>
public sealed class RolePrivilege
{
    /// <summary>Gets the tenant shared by both relationship endpoints.</summary>
    public Guid TenantId { get; init; }

    /// <summary>Gets the role providing the grant.</summary>
    public Guid RoleId { get; init; }

    /// <summary>Gets the granted permission code.</summary>
    public string PrivilegeCode { get; init; } = string.Empty;
}

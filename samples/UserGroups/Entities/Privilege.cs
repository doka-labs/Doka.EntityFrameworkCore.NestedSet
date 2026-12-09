namespace Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

/// <summary>Identifies a permission defined by the tenant's application policy.</summary>
public sealed class Privilege
{
    /// <summary>Gets the tenant owning this permission definition.</summary>
    public Guid TenantId { get; init; }

    /// <summary>Gets the stable permission code inside the tenant.</summary>
    public string Code { get; init; } = string.Empty;
}

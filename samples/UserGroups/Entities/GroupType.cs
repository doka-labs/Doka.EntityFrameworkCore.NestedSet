namespace Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

/// <summary>Defines an application group classification independently of structural depth.</summary>
public sealed class GroupType
{
    /// <summary>Gets the authorized tenant identity.</summary>
    public Guid TenantId { get; init; }

    /// <summary>Gets the application-assigned type identity.</summary>
    public int Id { get; init; }

    /// <summary>Gets the displayed type name.</summary>
    public string Name { get; init; } = string.Empty;
}

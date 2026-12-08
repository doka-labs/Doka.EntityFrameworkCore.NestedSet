namespace Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

/// <summary>Records an inclusive validity period for one stored direct group edge.</summary>
public sealed class GroupRelationPeriod
{
    /// <summary>Gets the authorized tenant identity.</summary>
    public Guid TenantId { get; init; }

    /// <summary>Gets the direct parent identity.</summary>
    public int ParentId { get; init; }

    /// <summary>Gets the direct child identity.</summary>
    public int ChildId { get; init; }

    /// <summary>Gets the inclusive first valid day.</summary>
    public DateOnly FromDate { get; init; }

    /// <summary>Gets the inclusive last valid day; null remains open.</summary>
    public DateOnly? ToDate { get; init; }
}

namespace Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

/// <summary>Represents a group in one tenant's hierarchy without requiring a tenant entity.</summary>
public sealed class UserGroup
{
    /// <summary>Gets the optional application group classification, independently of depth.</summary>
    public int? TypeId { get; init; }

    /// <summary>Gets whether this group is visible in the authorized sample view.</summary>
    public bool Visible { get; init; } = true;

    /// <summary>Gets the generated group key.</summary>
    public int Id { get; init; }

    /// <summary>Gets the tenant partition key; the hierarchy does not perform authorization.</summary>
    public Guid TenantId { get; init; }

    /// <summary>Gets the stable tree identity inside the tenant partition.</summary>
    public Guid TreeId { get; init; }

    /// <summary>Gets the direct parent key; null identifies the root.</summary>
    public int? ParentId { get; init; }

    /// <summary>Gets or sets the displayed group name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets the maintained inclusive left boundary.</summary>
    public long Left { get; init; }

    /// <summary>Gets the maintained inclusive right boundary.</summary>
    public long Right { get; init; }

    /// <summary>Gets the maintained depth; roots have depth zero.</summary>
    public int Depth { get; init; }

    /// <summary>Gets the maintained zero-based sibling position.</summary>
    public long Position { get; init; }

    /// <summary>Gets or sets the UTC payload timestamp maintained by the application's save customization.</summary>
    public DateTime UpdatedAtUtc { get; set; }
}

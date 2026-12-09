namespace Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

/// <summary>Defines one permitted membership metadata field.</summary>
public sealed class MembershipMetadataDefinition
{
    /// <summary>Gets the authorized tenant identity.</summary>
    public Guid TenantId { get; init; }

    /// <summary>Gets the catalog field code.</summary>
    public string FieldCode { get; init; } = string.Empty;

    /// <summary>Gets the supported scalar kind.</summary>
    public string ValueKind { get; init; } = "Text";

    /// <summary>Gets the group type owning this field definition.</summary>
    public int GroupTypeId { get; init; }
}

namespace Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

/// <summary>Stores one scalar value for one exact membership owner.</summary>
public sealed class MembershipMetadata
{
    /// <summary>Gets the authorized tenant identity.</summary>
    public Guid TenantId { get; init; }

    /// <summary>Gets the user identity.</summary>
    public int UserId { get; init; }

    /// <summary>Gets the group identity.</summary>
    public int UserGroupId { get; init; }

    /// <summary>Gets the classified group type used to validate the field.</summary>
    public int GroupTypeId { get; init; }

    /// <summary>Gets the defined field code.</summary>
    public string FieldCode { get; init; } = string.Empty;

    /// <summary>Gets the scalar routing value; null never matches.</summary>
    public string? Value { get; init; }
}

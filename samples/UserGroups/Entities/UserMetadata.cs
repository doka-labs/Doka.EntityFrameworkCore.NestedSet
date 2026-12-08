namespace Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

/// <summary>Stores one scalar value for one exact user owner.</summary>
public sealed class UserMetadata
{
    /// <summary>Gets the authorized tenant identity.</summary>
    public Guid TenantId { get; init; }

    /// <summary>Gets the user identity.</summary>
    public int UserId { get; init; }

    /// <summary>Gets the defined field code.</summary>
    public string FieldCode { get; init; } = string.Empty;

    /// <summary>Gets the scalar routing value; null never matches.</summary>
    public string? Value { get; init; }
}

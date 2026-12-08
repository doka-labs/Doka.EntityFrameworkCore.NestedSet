namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Represents application audit data whose key the database generates during persistence.</summary>
public sealed class GeneratedAuditRow
{
    /// <summary>Gets or initializes the store-generated identity.</summary>
    public int Id { get; init; }

    /// <summary>Gets or initializes the audited operation description.</summary>
    public string Value { get; init; } = "";
}

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Represents application data composed atomically with hierarchy operations.</summary>
public sealed class UnrelatedRow
{
    /// <summary>Gets or initializes the application-assigned identity.</summary>
    public int Id { get; init; }

    /// <summary>Gets or sets application data whose tracked state remains owned by the caller.</summary>
    public string Value { get; set; } = "";
}

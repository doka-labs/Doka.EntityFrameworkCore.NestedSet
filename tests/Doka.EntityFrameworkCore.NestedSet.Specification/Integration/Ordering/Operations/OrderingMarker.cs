namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Represents application work that must share the ordering save's transaction.</summary>
public sealed class OrderingMarker
{
    /// <summary>Gets or initializes the application identity.</summary>
    public int Id { get; init; }

    /// <summary>Gets or sets the application payload.</summary>
    public string Value { get; set; } = "";
}

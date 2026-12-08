namespace Doka.EntityFrameworkCore.NestedSet.Tests.Sqlite;

/// <summary>Represents payload whose entire hierarchy structure is stored in EF shadow properties.</summary>
internal sealed class ShadowNode
{
    /// <summary>Gets or initializes the application-assigned row and NodeKey identity.</summary>
    internal int Id { get; init; }

    /// <summary>Gets or initializes application payload.</summary>
    internal string Name { get; init; } = "";
}

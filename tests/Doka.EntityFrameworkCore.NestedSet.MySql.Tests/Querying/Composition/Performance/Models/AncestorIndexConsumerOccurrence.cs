namespace Doka.EntityFrameworkCore.NestedSet.Tests.MySql;

/// <summary>Represents a consumer occurrence independently of the selected hierarchy node.</summary>
internal sealed class AncestorIndexConsumerOccurrence
{
    /// <summary>Gets or initializes the occurrence identity.</summary>
    public int Id { get; init; }

    /// <summary>Gets or initializes the referenced node key.</summary>
    public int Node { get; init; }

    /// <summary>Gets or initializes the ordinary consumer selection label.</summary>
    public string Selection { get; init; } = string.Empty;
}

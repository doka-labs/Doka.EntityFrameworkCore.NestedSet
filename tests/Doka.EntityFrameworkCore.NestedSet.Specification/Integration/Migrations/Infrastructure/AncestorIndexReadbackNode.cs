namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Combines assigned hierarchy identities with a row-distinct database-generated result.</summary>
internal sealed class AncestorIndexReadbackNode
{
    /// <summary>Gets or initializes the application-assigned primary key.</summary>
    public int Id { get; init; }

    /// <summary>Gets or initializes the scope that isolates the tree.</summary>
    public int Scope { get; init; }

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public int TreeId { get; init; }

    /// <summary>Gets or initializes the immediate parent identity.</summary>
    public int? ParentId { get; init; }

    /// <summary>Gets or initializes the left interval boundary.</summary>
    public long Left { get; init; }

    /// <summary>Gets or initializes the right interval boundary.</summary>
    public long Right { get; init; }

    /// <summary>Gets or initializes the depth below the root.</summary>
    public int Depth { get; init; }

    /// <summary>Gets or initializes the sibling position.</summary>
    public long Position { get; init; }

    /// <summary>Gets or initializes the independent input used to detect generated-result permutations.</summary>
    public int Input { get; init; }

    /// <summary>Gets or initializes the generated result that must return to its own input entity.</summary>
    public long Stamp { get; init; }
}

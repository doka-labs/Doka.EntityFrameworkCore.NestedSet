namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>A string scope whose aliases follow an explicit case-insensitive database collation.</summary>
public sealed class CompiledScope
{
    /// <summary>Gets or initializes the persistent application-owned anchor key.</summary>
    public string Id { get; init; } = string.Empty;
}

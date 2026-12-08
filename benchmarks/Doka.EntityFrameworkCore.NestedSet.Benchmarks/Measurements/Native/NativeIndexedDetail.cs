namespace Doka.EntityFrameworkCore.NestedSet.Benchmarks;

/// <summary>Stores an owned reference in its hierarchy principal's table.</summary>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
internal sealed class NativeIndexedDetail
{
    /// <summary>Gets or sets the reference payload that must survive subtree projection.</summary>
    internal string Caption { get; set; } = string.Empty;
}

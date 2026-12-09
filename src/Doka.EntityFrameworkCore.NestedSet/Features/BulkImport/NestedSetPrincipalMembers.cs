namespace Doka.EntityFrameworkCore.NestedSet.Features.BulkImport;

/// <summary>Caches the CLR member through which EF Core reads a mapped principal property.</summary>
/// <remarks>Only immutable getter metadata is retained; current values and configured equality stay live.</remarks>
internal static class NestedSetPrincipalMembers
{
    private static readonly ConditionalWeakTable<IProperty, MemberInfo> s_members = new();

    /// <summary>Gets the field or property EF Core resolves for a non-shadow property.</summary>
    /// <param name="property">The mapped property metadata.</param>
    /// <returns>The resolved CLR member, cached for the lifetime of the metadata.</returns>
    internal static MemberInfo Get(
        IProperty property
    ) => s_members.GetValue(property, static metadata => metadata.GetMemberInfo(false, false));
}

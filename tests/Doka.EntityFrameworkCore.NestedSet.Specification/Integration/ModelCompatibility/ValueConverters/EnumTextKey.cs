namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Uses EF's built-in enum-to-string conversion for assigned node identities.</summary>
/// <remarks>The shared text-key cases reach every member by parsing its name with Enum.Parse.</remarks>
[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
internal enum EnumTextKey
{
    Root,
    Child,
    Other,
    Leaf,
    Missing,
}

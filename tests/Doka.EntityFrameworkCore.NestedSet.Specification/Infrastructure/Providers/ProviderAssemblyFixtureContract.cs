namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Checks the complete assembly fixture registration set without activating resources.</summary>
internal static class ProviderAssemblyFixtureContract
{
    /// <summary>
    /// Requires the shared server fixture and exactly one migration fixture for each engine owned by the executable.
    /// </summary>
    /// <param name="registrations">The fixture types of the executable's assembly fixture attributes.</param>
    /// <param name="assemblyName">The executable test assembly whose engines own the registrations.</param>
    /// <returns>Missing and unexpected fixture registrations, or an empty list when the complete set matches.</returns>
    internal static IReadOnlyList<string> FindErrors(
        IEnumerable<Type> registrations,
        string assemblyName
    )
    {
        ArgumentNullException.ThrowIfNull(registrations);
        var expected = ProviderEngineOwnership
            .OwnedBy(assemblyName)
            .Select(engine => typeof(ProviderFixture<,>).MakeGenericType(typeof(MigrationFixture), engine.MarkerType))
            .Append(typeof(TestDatabaseServers))
            .ToHashSet();

        // WHY: xUnit initializes every registered assembly fixture when the assembly starts. Filtering registrations
        // by resource would hide unexpected owners which are still initialized.
        var registered = registrations.ToHashSet();
        var errors = new List<string>();

        foreach (var missing in expected
            .Except(registered)
            .OrderBy(type => type.FullName, StringComparer.Ordinal))
        {
            errors.Add($"{assemblyName}: missing assembly fixture '{missing}'.");
        }

        foreach (var unexpected in registered
            .Except(expected)
            .OrderBy(type => type.FullName, StringComparer.Ordinal))
        {
            errors.Add($"{assemblyName}: unexpected assembly fixture '{unexpected}'.");
        }

        return errors;
    }
}

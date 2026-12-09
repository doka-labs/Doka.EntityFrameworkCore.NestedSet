namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Keeps ordinary migrations of the shipping assemblies independent of the optional SafeMigrations adapters.</summary>
public sealed class MigrationAssemblyTests
{
    /// <summary>Checks that the shipping assemblies do not acquire optional integration dependencies.</summary>
    [Fact]
    public void GetReferencedAssemblies_ShippingAssemblies_DoNotReferenceSafeMigrations()
    {
        // Arrange
        var assemblies = new[]
        {
            typeof(NestedSetBounds).Assembly,
            typeof(NestedSet<>).Assembly,
            typeof(MySqlNestedSetOptionsBuilderExtensions).Assembly,
            typeof(PostgresNestedSetOptionsBuilderExtensions).Assembly,
            typeof(SqliteNestedSetOptionsBuilderExtensions).Assembly,
            typeof(SqlServerNestedSetOptionsBuilderExtensions).Assembly,
        };

        // Act
        var references = assemblies
            .SelectMany(x => x.GetReferencedAssemblies())
            .Select(x => x.Name)
            .ToArray();

        // Assert
        Assert.DoesNotContain(references, x => x?.Contains("SafeMigrations", StringComparison.Ordinal) == true);
    }
}

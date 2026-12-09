namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public sealed partial class UnicodeIdentityLengthTests
{
    /// <summary>Accepts a converted stored string whose converter-owned prefix keeps it within eight scalars.</summary>
    /// <param name="engine">The character-count provider.</param>
    /// <param name="scopeRole">Whether Scope carries the converted value.</param>
    [Theory]
    [InlineData("MySql", false)]
    [InlineData("MySql", true)]
    [InlineData("MariaDb", false)]
    [InlineData("MariaDb", true)]
    [InlineData("PostgreSql", false)]
    [InlineData("PostgreSql", true)]
    public void Construct_ConvertedStringWithinBoundary_IsAccepted(
        string engine,
        bool scopeRole
    )
    {
        // Arrange
        using var context = new UnicodeContext(engine);
        var entityType = context.Model.FindEntityType(UnicodeContext.Converted)!;
        var input = new ConvertedIdentity("\U0001f600\U0001f601\U0001f602\U0001f603\U0001f604\U0001f605\U0001f606");

        // Act
        var request = new NestedSetTreeLockRequest<ConvertedIdentity, ConvertedIdentity>(
            entityType,
            scopeRole
                ? input
                : new ConvertedIdentity("scope"),
            scopeRole
                ? new ConvertedIdentity("tree")
                : input,
            NestedSetTreeLockMode.Existing);

        // Assert
        Assert.Equal(
            input,
            scopeRole
                ? request.Scope
                : request.TreeId);

        AssertNoDatabaseAccess(context);
    }

    /// <summary>Rejects a converted stored string whose converter-owned prefix takes it past eight scalars.</summary>
    /// <param name="engine">The character-count provider.</param>
    /// <param name="scopeRole">Whether Scope carries the converted value.</param>
    [Theory]
    [InlineData("MySql", false)]
    [InlineData("MySql", true)]
    [InlineData("MariaDb", false)]
    [InlineData("MariaDb", true)]
    [InlineData("PostgreSql", false)]
    [InlineData("PostgreSql", true)]
    public void Construct_ConvertedStringBeyondBoundary_IsRejected(
        string engine,
        bool scopeRole
    )
    {
        // Arrange
        using var context = new UnicodeContext(engine);
        var entityType = context.Model.FindEntityType(UnicodeContext.Converted)!;
        var input = new ConvertedIdentity("\U0001f600\U0001f601\U0001f602\U0001f603\U0001f604\U0001f605\U0001f606x");

        // Act
        var error = Record.Exception(() => new NestedSetTreeLockRequest<ConvertedIdentity, ConvertedIdentity>(
            entityType,
            scopeRole
                ? input
                : new ConvertedIdentity("scope"),
            scopeRole
                ? new ConvertedIdentity("tree")
                : input,
            NestedSetTreeLockMode.Existing));

        // Assert
        Assert.Equal(
            scopeRole
                ? "Scope"
                : "TreeId",
            Assert.IsType<ArgumentException>(error)
                .ParamName);

        AssertNoDatabaseAccess(context);
    }

    /// <summary>Accepts a Unicode application identity whose UTF-8 conversion fits the binary byte limit.</summary>
    /// <param name="engine">The provider finalizing the binary mapping.</param>
    /// <param name="scopeRole">Whether Scope carries the converted binary identity.</param>
    [Theory]
    [MemberData(nameof(BinaryRoles))]
    public void Construct_ConvertedBinaryWithinBoundary_IsAccepted(
        string engine,
        bool scopeRole
    )
    {
        // Arrange
        using var context = new UnicodeContext(engine);
        var entityType = context.Model.FindEntityType(UnicodeContext.Binary)!;
        var input = "\U0001f600\U0001f601";

        // Act
        var request = new NestedSetTreeLockRequest<string, string>(
            entityType,
            scopeRole
                ? input
                : "scope",
            scopeRole
                ? "tree"
                : input,
            NestedSetTreeLockMode.Existing);

        // Assert
        Assert.Same(
            input,
            scopeRole
                ? request.Scope
                : request.TreeId);

        AssertNoDatabaseAccess(context);
    }

    /// <summary>Rejects a Unicode application identity whose UTF-8 conversion exceeds the binary byte limit.</summary>
    /// <param name="engine">The provider finalizing the binary mapping.</param>
    /// <param name="scopeRole">Whether Scope carries the converted binary identity.</param>
    [Theory]
    [MemberData(nameof(BinaryRoles))]
    public void Construct_ConvertedBinaryBeyondBoundary_IsRejected(
        string engine,
        bool scopeRole
    )
    {
        // Arrange
        using var context = new UnicodeContext(engine);
        var entityType = context.Model.FindEntityType(UnicodeContext.Binary)!;
        var input = "\U0001f600\U0001f601x";

        // Act
        var error = Record.Exception(() => new NestedSetTreeLockRequest<string, string>(
            entityType,
            scopeRole
                ? input
                : "scope",
            scopeRole
                ? "tree"
                : input,
            NestedSetTreeLockMode.Existing));

        // Assert
        Assert.Equal(
            scopeRole
                ? "Scope"
                : "TreeId",
            Assert.IsType<ArgumentException>(error)
                .ParamName);

        AssertNoDatabaseAccess(context);
    }

    /// <summary>Supplies both binary identity roles on each supported provider.</summary>
    public static TheoryData<string, bool> BinaryRoles()
    {
        var data = new TheoryData<string, bool>();

        foreach (var engine in new[]
            {
                "MySql",
                "MariaDb",
                "PostgreSql",
                "SqlServer",
                "Sqlite",
            })
        {
            data.Add(engine, false);
            data.Add(engine, true);
        }

        return data;
    }

    /// <summary>Rejects malformed UTF-16 after conversion to the provider string.</summary>
    /// <param name="engine">The provider supplying the known character mapping.</param>
    /// <param name="scopeRole">Whether Scope contains the malformed converted identity.</param>
    [Theory]
    [InlineData("MySql", false)]
    [InlineData("MySql", true)]
    [InlineData("MariaDb", false)]
    [InlineData("MariaDb", true)]
    [InlineData("PostgreSql", false)]
    [InlineData("PostgreSql", true)]
    public void Construct_ConvertedString_RejectsMalformedProviderRepresentation(
        string engine,
        bool scopeRole
    )
    {
        // Arrange
        using var context = new UnicodeContext(engine);
        var entityType = context.Model.FindEntityType(UnicodeContext.Converted)!;
        var input = new ConvertedIdentity("a\ud800");

        // Act
        var error = Record.Exception(() => new NestedSetTreeLockRequest<ConvertedIdentity, ConvertedIdentity>(
            entityType,
            scopeRole
                ? input
                : new ConvertedIdentity("scope"),
            scopeRole
                ? new ConvertedIdentity("tree")
                : input,
            NestedSetTreeLockMode.Existing));

        // Assert
        Assert.Equal(
            scopeRole
                ? "Scope"
                : "TreeId",
            Assert.IsType<ArgumentException>(error)
                .ParamName);

        AssertNoDatabaseAccess(context);
    }
}

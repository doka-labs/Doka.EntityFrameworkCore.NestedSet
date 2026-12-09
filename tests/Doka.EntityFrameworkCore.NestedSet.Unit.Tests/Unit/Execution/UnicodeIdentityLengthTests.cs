namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Verifies mapped identity lengths without creating a connection or changing identity contents.</summary>
public sealed partial class UnicodeIdentityLengthTests
{
    /// <summary>Accepts exactly the native character boundary for either role before any database access.</summary>
    /// <param name="engine">The provider whose character mapping owns the length semantics.</param>
    /// <param name="scopeRole">Whether Scope rather than TreeId carries the tested value.</param>
    /// <param name="value">Exactly eight Unicode scalar values, including independent combining marks.</param>
    [Theory]
    [MemberData(nameof(CharacterBoundaries))]
    public void Construct_KnownCharacterMappingAtBoundary_IsAcceptedBeforeDatabaseAccess(
        string engine,
        bool scopeRole,
        string value
    )
    {
        // Arrange
        using var context = new UnicodeContext(engine);
        var entityType = context.Model.FindEntityType(UnicodeContext.Raw)!;

        // Act
        var request = new NestedSetTreeLockRequest<string, string>(
            entityType,
            scopeRole
                ? value
                : "scope",
            scopeRole
                ? "tree"
                : value,
            NestedSetTreeLockMode.Existing);

        // Assert
        Assert.Same(
            value,
            scopeRole
                ? request.Scope
                : request.TreeId);

        AssertNoDatabaseAccess(context);
    }

    /// <summary>Rejects the first scalar beyond the native character boundary for either role.</summary>
    /// <param name="engine">The provider whose character mapping owns the length semantics.</param>
    /// <param name="scopeRole">Whether Scope rather than TreeId carries the tested value.</param>
    /// <param name="value">Exactly eight Unicode scalar values, including independent combining marks.</param>
    [Theory]
    [MemberData(nameof(CharacterBoundaries))]
    public void Construct_KnownCharacterMappingBeyondBoundary_IsRejectedBeforeDatabaseAccess(
        string engine,
        bool scopeRole,
        string value
    )
    {
        // Arrange
        using var context = new UnicodeContext(engine);
        var entityType = context.Model.FindEntityType(UnicodeContext.Raw)!;
        var input = value + "x";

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
        var argument = Assert.IsType<ArgumentException>(error);
        Assert.Equal(
            scopeRole
                ? "Scope"
                : "TreeId",
            argument.ParamName);

        Assert.StartsWith($"{argument.ParamName} exceeds the mapped maximum length of 8.", argument.Message);
        AssertNoDatabaseAccess(context);
    }

    /// <summary>Supplies both identity roles and every eight-scalar boundary value on each known provider.</summary>
    public static TheoryData<string, bool, string> CharacterBoundaries()
    {
        var data = new TheoryData<string, bool, string>();
        string[] values =
        [
            "abcdefgh",
            "\u00e4\u03a9\u4e2d\u00f1\u0416\u00e9\u3042\u20ac",
            "\U0001f600\U0001f601\U0001f602\U0001f603\U0001f604\U0001f605\U0001f606\U0001f607",
            "ab\U0001f600c\U0001f601def",
            "e\u0301e\u0301e\u0301e\u0301",
        ];

        foreach (var engine in new[] { "MySql", "MariaDb", "PostgreSql" })
        {
            foreach (var scope in new[] { false, true })
            {
                foreach (var value in values)
                {
                    data.Add(engine, scope, value);
                }
            }
        }

        return data;
    }

    /// <summary>Rejects malformed UTF-16 before replacement characters can alias stored identities.</summary>
    /// <param name="engine">The provider whose known character mapping requires scalar validation.</param>
    /// <param name="scopeRole">Whether the malformed value belongs to Scope.</param>
    /// <param name="shape">The unpaired or incorrectly ordered surrogate sequence to construct locally.</param>
    [Theory]
    [MemberData(nameof(MalformedCharacters))]
    public void Construct_KnownCharacterMapping_RejectsMalformedSurrogatesBeforeDatabaseAccess(
        string engine,
        bool scopeRole,
        string shape
    )
    {
        // Arrange
        using var context = new UnicodeContext(engine);
        var entityType = context.Model.FindEntityType(UnicodeContext.Raw)!;
        var value = shape switch
        {
            "high" => "\ud800",
            "low" => "\udc00",
            "high-ascii" => "\ud800a",
            "high-high" => "\ud800\ud800",
            "low-high" => "\udc00\ud800",
            "ascii-high" => "a\ud800",
            "valid-high" => "\U0001f600\ud800",
            "valid-low" => "\U0001f600\udc00",
            _ => throw new ArgumentOutOfRangeException(nameof(shape)),
        };

        // Act
        var error = Record.Exception(() => new NestedSetTreeLockRequest<string, string>(
            entityType,
            scopeRole
                ? value
                : "scope",
            scopeRole
                ? "tree"
                : value,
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

    /// <summary>Supplies ASCII labels so discovery never needs to transport lone surrogates.</summary>
    public static TheoryData<string, bool, string> MalformedCharacters()
    {
        var data = new TheoryData<string, bool, string>();

        foreach (var engine in new[] { "MySql", "MariaDb", "PostgreSql" })
        {
            foreach (var scope in new[] { false, true })
            {
                foreach (var shape in new[]
                    {
                        "high",
                        "low",
                        "high-ascii",
                        "high-high",
                        "low-high",
                        "ascii-high",
                        "valid-high",
                        "valid-low",
                    })
                {
                    data.Add(engine, scope, shape);
                }
            }
        }

        return data;
    }

    /// <summary>Accepts four supplementary scalars within the existing UTF-16 boundary of other providers.</summary>
    /// <param name="engine">The conservative provider.</param>
    /// <param name="scopeRole">Whether Scope carries the boundary value.</param>
    [Theory]
    [InlineData("SqlServer", false)]
    [InlineData("SqlServer", true)]
    [InlineData("Sqlite", false)]
    [InlineData("Sqlite", true)]
    public void Construct_OtherProvidersUtf16WithinBoundary_IsAccepted(
        string engine,
        bool scopeRole
    )
    {
        // Arrange
        using var context = new UnicodeContext(engine);
        var entityType = context.Model.FindEntityType(UnicodeContext.Raw)!;
        var input = "\U0001f600\U0001f601\U0001f602\U0001f603";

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

    /// <summary>Rejects five supplementary scalars beyond the existing UTF-16 boundary of other providers.</summary>
    /// <param name="engine">The conservative provider.</param>
    /// <param name="scopeRole">Whether Scope carries the boundary value.</param>
    [Theory]
    [InlineData("SqlServer", false)]
    [InlineData("SqlServer", true)]
    [InlineData("Sqlite", false)]
    [InlineData("Sqlite", true)]
    public void Construct_OtherProvidersUtf16BeyondBoundary_IsRejected(
        string engine,
        bool scopeRole
    )
    {
        // Arrange
        using var context = new UnicodeContext(engine);
        var entityType = context.Model.FindEntityType(UnicodeContext.Raw)!;
        var input = "\U0001f600\U0001f601\U0001f602\U0001f603\U0001f604";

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

    /// <summary>Allows a supplementary TreeId at the boundary without inventing or validating a Scope.</summary>
    /// <param name="engine">The known character-count provider.</param>
    [Theory]
    [InlineData("MySql")]
    [InlineData("MariaDb")]
    [InlineData("PostgreSql")]
    public void Construct_ScopelessCharacterMappingAtBoundary_RetainsExactTreeIdentity(
        string engine
    )
    {
        // Arrange
        using var context = new UnicodeContext(engine);
        var entityType = context.Model.FindEntityType(UnicodeContext.Scopeless)!;
        const string input = "\U0001f600\U0001f601\U0001f602\U0001f603\U0001f604\U0001f605\U0001f606\U0001f607";

        // Act
        var request = new NestedSetTreeLockRequest<string, NestedSetNoScope>(
            entityType,
            default,
            input,
            NestedSetTreeLockMode.New);

        // Assert
        Assert.Same(input, request.TreeId);
        Assert.Null(((INestedSetTreeLockRequest)request).ScopeValue);
        Assert.Null(request.Mapping.SourceScope);
        AssertNoDatabaseAccess(context);
    }

    /// <summary>Rejects a scopeless TreeId one scalar beyond its mapped boundary.</summary>
    /// <param name="engine">The known character-count provider.</param>
    [Theory]
    [InlineData("MySql")]
    [InlineData("MariaDb")]
    [InlineData("PostgreSql")]
    public void Construct_ScopelessCharacterMappingBeyondBoundary_IsRejected(
        string engine
    )
    {
        // Arrange
        using var context = new UnicodeContext(engine);
        var entityType = context.Model.FindEntityType(UnicodeContext.Scopeless)!;
        const string input = "\U0001f600\U0001f601\U0001f602\U0001f603\U0001f604\U0001f605\U0001f606\U0001f607x";

        // Act
        var error = Record.Exception(() => new NestedSetTreeLockRequest<string, NestedSetNoScope>(
            entityType,
            default,
            input,
            NestedSetTreeLockMode.New));

        // Assert
        Assert.Equal(
            "TreeId",
            Assert.IsType<ArgumentException>(error)
                .ParamName);

        AssertNoDatabaseAccess(context);
    }

    /// <summary>Rejects a malformed scopeless TreeId before a registry reservation can issue a command.</summary>
    /// <param name="engine">The known character-count provider.</param>
    [Theory]
    [InlineData("MySql")]
    [InlineData("MariaDb")]
    [InlineData("PostgreSql")]
    public void Construct_ScopelessCharacterMapping_RejectsMalformedTreeIdentity(
        string engine
    )
    {
        // Arrange
        using var context = new UnicodeContext(engine);
        var entityType = context.Model.FindEntityType(UnicodeContext.Scopeless)!;

        // Act
        var error = Record.Exception(() => new NestedSetTreeLockRequest<string, NestedSetNoScope>(
            entityType,
            default,
            "a\ud800",
            NestedSetTreeLockMode.New));

        // Assert
        Assert.Equal(
            "TreeId",
            Assert.IsType<ArgumentException>(error)
                .ParamName);

        AssertNoDatabaseAccess(context);
    }

    /// <summary>Proves that model-only validation never opened or changed the database.</summary>
    private static void AssertNoDatabaseAccess(
        DbContext context
    )
    {
        Assert.Equal(
            ConnectionState.Closed,
            context.Database.GetDbConnection()
                .State);

        Assert.Null(context.Database.CurrentTransaction);
        Assert.Empty(context.ChangeTracker.Entries());
    }
}

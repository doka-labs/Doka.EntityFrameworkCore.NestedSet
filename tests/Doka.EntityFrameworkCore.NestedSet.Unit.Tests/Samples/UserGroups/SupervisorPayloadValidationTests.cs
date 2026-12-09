namespace Doka.EntityFrameworkCore.NestedSet.Tests.Samples.UserGroups;

/// <summary>
/// Validates the real sample's finite scalar catalog independently of database foreign-key enforcement.
/// </summary>
public sealed class SupervisorPayloadValidationTests
{
    /// <summary>Unknown fields, unsupported kinds, non-ASCII routing, and reversed periods fail before I/O.</summary>
    /// <param name="shape">The invalid payload shape passed to the real sample validator.</param>
    [Theory]
    [InlineData("unknown-field")]
    [InlineData("unsupported-kind")]
    [InlineData("non-ascii")]
    [InlineData("reversed-period")]
    [InlineData("reversed-membership")]
    [InlineData("reversed-local-role")]
    [InlineData("reversed-global-role")]
    public async Task Validate_InvalidPayload_IsRejectedBeforeIo(
        string shape
    )
    {
        // Arrange
        await using var context = CreateContext();
        await context.AddAsync(Payload(shape), CancellationToken.None);

        // Act
        // WHY: Record.Exception runs the callback to completion before it returns, and the captured
        // disposable is disposed only after this call has returned.
        // ReSharper disable once AccessToDisposedClosure
        var error = Record.Exception(() => SupervisorPayloadValidation.Validate(context));

        // Assert
        Assert.IsType<ArgumentException>(error);
        Assert.NotEqual(
            ConnectionState.Open,
            context.Database.GetDbConnection()
                .State);
    }

    /// <summary>Text, missing, and empty routing values pass unchanged without I/O.</summary>
    /// <param name="shape">The valid payload shape passed to the real sample validator.</param>
    /// <param name="expected">The routing value the validated payload must still carry.</param>
    [Theory]
    [InlineData("text", "lane-blue ")]
    [InlineData("null", null)]
    [InlineData("empty", "")]
    public async Task Validate_ValidRoutingValue_IsAcceptedUnchangedBeforeIo(
        string shape,
        string? expected
    )
    {
        // Arrange
        await using var context = CreateContext();
        var payload = (UserMetadata)Payload(shape);
        await context.AddAsync(payload, CancellationToken.None);

        // Act
        SupervisorPayloadValidation.Validate(context);

        // Assert
        Assert.Equal(expected, payload.Value);
        Assert.Equal(
            EntityState.Added,
            context.Entry(payload)
                .State);

        Assert.NotEqual(
            ConnectionState.Open,
            context.Database.GetDbConnection()
                .State);
    }

    /// <summary>Creates a SQLite sample context that is never opened by validation.</summary>
    private static UserGroupContext CreateContext() => new(
        new DbContextOptionsBuilder<UserGroupContext>().UseSqlite(
                "Data Source=:memory:",
                provider => provider.UseNestedSets())
            .Options);

    /// <summary>Creates one payload of the given shape for the sample validator.</summary>
    /// <param name="shape">The payload shape.</param>
    /// <returns>The unsaved payload entity.</returns>
    private static object Payload(
        string shape
    ) => shape switch
    {
        "unknown-field" => new UserMetadataDefinition
        {
            FieldCode = "Unknown",
            ValueKind = "Text",
        },
        "unsupported-kind" => new UserMetadataDefinition
        {
            FieldCode = "Route",
            ValueKind = "Int32",
        },
        "reversed-period" => new GroupRelationPeriod
        {
            ParentId = 1,
            ChildId = 2,
            FromDate = new DateOnly(2026, 10, 2),
            ToDate = new DateOnly(2026, 10, 1),
        },
        "reversed-membership" => new UserGroupMembership
        {
            UserId = 1,
            UserGroupId = 2,
            FromDate = new DateOnly(2026, 10, 2),
            ToDate = new DateOnly(2026, 10, 1),
        },
        "reversed-local-role" => new MembershipRole
        {
            UserId = 1,
            UserGroupId = 2,
            RoleId = Guid.NewGuid(),
            FromDate = new DateOnly(2026, 10, 2),
            ToDate = new DateOnly(2026, 10, 1),
        },
        "reversed-global-role" => new UserRole
        {
            UserId = 1,
            RoleId = Guid.NewGuid(),
            FromDate = new DateOnly(2026, 10, 2),
            ToDate = new DateOnly(2026, 10, 1),
        },
        _ => new UserMetadata
        {
            UserId = 1,
            FieldCode = "Route",
            Value = shape switch
            {
                "non-ascii" => "caf\u00e9",
                "null" => null,
                "empty" => string.Empty,
                _ => "lane-blue ",
            },
        },
    };
}

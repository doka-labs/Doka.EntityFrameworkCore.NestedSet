namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Verifies that a hierarchy rejects complex properties of its owned types, which EF Core 11 cannot query.</summary>
public sealed partial class OwnedComplexPropertyTests
{
    /// <summary>A complex property on an owned type, directly or below another owned type, rejects the model.</summary>
    /// <param name="variant">Whether the complex property sits on the owned type or on an owned type it owns.</param>
    [Theory]
    [InlineData("owned")]
    [InlineData("nested-owned")]
    public void Model_ComplexPropertyOnOwnedType_IsRejected(
        string variant
    )
    {
        // Arrange
        using var context = new OwnedComplexContext(variant);

        // Act
        // WHY: Record.Exception runs the callback before it returns, and the context is disposed only afterward.
        // ReSharper disable once AccessToDisposedClosure
        var error = Record.Exception(() => context.Model);

        // Assert
        var rejection = Assert.IsType<InvalidOperationException>(error);
        Assert.Contains("complex property 'Address'", rejection.Message, StringComparison.Ordinal);
        Assert.Contains("https://github.com/dotnet/efcore/issues/33170", rejection.Message, StringComparison.Ordinal);
    }

    /// <summary>Owned types without complex properties and complex properties of the hierarchy entity stay valid.</summary>
    /// <param name="variant">The supported placement of the values.</param>
    [Theory]
    [InlineData("owned-plain")]
    [InlineData("entity-complex")]
    public void Model_SupportedOwnedOrComplexMapping_IsAccepted(
        string variant
    )
    {
        // Arrange
        using var context = new OwnedComplexContext(variant);

        // Act
        var node = context.Model.FindEntityType(typeof(OwnedComplexNode));

        // Assert
        Assert.NotNull(node);
        Assert.Equal(
            variant == "entity-complex",
            node.FindComplexProperty(nameof(OwnedComplexNode.Address)) is not null);
    }
}

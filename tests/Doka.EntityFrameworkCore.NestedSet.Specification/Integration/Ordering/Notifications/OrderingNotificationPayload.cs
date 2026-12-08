namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Represents pending notification-tracked application data unrelated to hierarchy coordinates.</summary>
public sealed class OrderingNotificationPayload : OrderingNotificationEntity
{
    /// <summary>Gets or initializes the application-assigned identity.</summary>
    public int Id
    {
        get;
        init => SetValue(ref field, value, nameof(Id));
    }

    /// <summary>Gets or sets an ordinary scalar for which EF does not retain an original value.</summary>
    public string Value
    {
        get;
        set => SetValue(ref field, value, nameof(Value));
    } = "";
}

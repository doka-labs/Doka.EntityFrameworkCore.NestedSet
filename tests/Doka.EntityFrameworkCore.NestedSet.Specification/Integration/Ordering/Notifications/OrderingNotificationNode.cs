namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Exercises an ordered hierarchy whose scalar coordinates have no original-value slots.</summary>
public sealed class OrderingNotificationNode : OrderingNotificationEntity, IScopedNestedSetNode<int, Guid, int>
{
    /// <summary>Gets or initializes the optional direct parent.</summary>
    public int? ParentId
    {
        get;
        init => SetValue(ref field, value, nameof(ParentId));
    }

    /// <summary>Gets or sets the alphabetic sibling ordering value.</summary>
    public string Name
    {
        get;
        set => SetValue(ref field, value, nameof(Name));
    } = "";

    /// <summary>Gets or initializes the stable tree identity.</summary>
    public Guid TreeId
    {
        get;
        init => SetValue(ref field, value, nameof(TreeId));
    }

    /// <inheritdoc />
    public int Id
    {
        get;
        init => SetValue(ref field, value, nameof(Id));
    }

    /// <summary>Gets or initializes the isolated forest scope.</summary>
    public int Scope
    {
        get;
        init => SetValue(ref field, value, nameof(Scope));
    }

    /// <inheritdoc />
    public long Left
    {
        get;
        init => SetValue(ref field, value, nameof(Left));
    }

    /// <inheritdoc />
    public long Right
    {
        get;
        init => SetValue(ref field, value, nameof(Right));
    }

    /// <inheritdoc />
    public int Depth
    {
        get;
        init => SetValue(ref field, value, nameof(Depth));
    }

    /// <inheritdoc />
    public long Position
    {
        get;
        init => SetValue(ref field, value, nameof(Position));
    }
}

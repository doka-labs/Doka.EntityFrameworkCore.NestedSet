namespace Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups;

/// <summary>Represents an employee in a tenant-owned supervisor hierarchy.</summary>
public sealed class User
{
    /// <summary>Gets whether this user is visible in the authorized sample view.</summary>
    public bool Visible { get; init; } = true;

    /// <summary>Gets the generated employee key.</summary>
    public int Id { get; init; }

    /// <summary>Gets the tenant shared by the supervisor tree and group membership.</summary>
    public Guid TenantId { get; init; }

    /// <summary>Gets the direct supervisor key; null identifies the top-level manager.</summary>
    public int? SupervisorId { get; init; }

    /// <summary>Gets the employee's displayed name.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>Gets the employee's business position, independently of tree ordering.</summary>
    public string Position { get; init; } = string.Empty;

    /// <summary>Gets the number of supervisors above this employee.</summary>
    public int Depth { get; init; }
}

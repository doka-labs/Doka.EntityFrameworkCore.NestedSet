namespace Doka.EntityFrameworkCore.NestedSet.SqlServer;

internal sealed partial class SqlServerNestedSetProvider
{
    /// <inheritdoc />

    // WHY: Regular and delimited identifiers both allow 1 through 128 characters, so a longer registry name is
    // reported while the model is built instead of when the server rejects the first DDL statement.
    // https://learn.microsoft.com/en-us/sql/relational-databases/databases/database-identifiers
    internal override int? MaxIdentifierLength => 128;

    /// <inheritdoc />

    // WHY: A leading number sign denotes a temporary table even inside delimiters, which a registry cannot be.
    // https://learn.microsoft.com/en-us/sql/relational-databases/databases/database-identifiers
    internal override bool IsReservedTableName(
        string name
    ) => name.StartsWith('#');

    /// <inheritdoc />
    internal override string AncestorFlagSql(
        string predicate
    ) => $"CONVERT(bit, CASE WHEN {predicate} THEN 1 ELSE 0 END)";

    /// <inheritdoc />
    internal override bool IsCompatibleIndexAnnotation(
        IConventionAnnotation annotation
    ) => annotation.Name switch
    {
        "SqlServer:Include" => annotation.Value is string[],
        "SqlServer:Clustered" or "SqlServer:Online" => annotation.Value is bool,
        "SqlServer:FillFactor" => annotation.Value is >= 1 and <= 100,
        "SqlServer:SortInTempDb" => annotation.Value is bool,
        _ => false,
    };
}

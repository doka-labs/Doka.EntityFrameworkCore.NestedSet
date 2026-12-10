namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Classifies executed commands by their leading statement keyword.</summary>
internal static class SqlStatements
{
    // WHY: EF Core 11 prepends this to ExecuteUpdate and ExecuteDelete on SQL Server so that the affected row count
    // is reported even after an earlier SET NOCOUNT ON on the same connection; the statement itself follows it.
    // https://github.com/dotnet/efcore/pull/37827
    private const string NoCountOff = "SET NOCOUNT OFF;";

    /// <summary>Checks whether the command's statement starts with a keyword such as UPDATE or DELETE.</summary>
    /// <param name="commandText">The executed command text.</param>
    /// <param name="keyword">The leading SQL keyword.</param>
    /// <returns>Whether the statement after leading whitespace and the row-count prefix starts with the keyword.</returns>
    internal static bool StartsWith(
        string commandText,
        string keyword
    )
    {
        var statement = commandText.TrimStart();
        if (statement.StartsWith(NoCountOff, StringComparison.OrdinalIgnoreCase))
        {
            statement = statement[NoCountOff.Length..]
                .TrimStart();
        }

        return statement.StartsWith(keyword, StringComparison.OrdinalIgnoreCase);
    }
}

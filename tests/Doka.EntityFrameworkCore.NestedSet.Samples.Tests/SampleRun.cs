namespace Doka.EntityFrameworkCore.NestedSet.Samples.Tests;

/// <summary>Holds the exit code and the captured writers of one in-process sample invocation.</summary>
/// <param name="ExitCode">The exit code the sample entry returned.</param>
/// <param name="Output">The text the sample wrote to its output writer.</param>
/// <param name="Error">The text the sample wrote to its error writer.</param>
internal sealed record SampleRun(
    int ExitCode,
    string Output,
    string Error
)
{
    /// <summary>Runs a sample entry with fresh writers.</summary>
    /// <param name="entry">The sample entry method that Program.Main also uses.</param>
    /// <param name="args">The command-line arguments of the invocation.</param>
    /// <param name="sqliteDirectory">The SQLite directory owned by the test.</param>
    /// <param name="cancellationToken">Cancels the invocation.</param>
    /// <returns>The exit code and the captured writers.</returns>
    internal static async Task<SampleRun> RunAsync(
        Func<string[], TextWriter, TextWriter, string?, CancellationToken, Task<int>> entry,
        string[] args,
        string? sqliteDirectory,
        CancellationToken cancellationToken
    )
    {
        await using var output = new StringWriter();
        await using var error = new StringWriter();
        var exitCode = await entry(args, output, error, sqliteDirectory, cancellationToken);

        return new SampleRun(exitCode, output.ToString(), error.ToString());
    }
}

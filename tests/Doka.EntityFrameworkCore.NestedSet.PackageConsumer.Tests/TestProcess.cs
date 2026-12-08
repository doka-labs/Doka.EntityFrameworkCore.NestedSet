namespace Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests;

/// <summary>Runs an external program to its end and returns its exit code and output.</summary>
internal static class TestProcess
{
    /// <summary>Starts a program and waits for its exit.</summary>
    /// <param name="fileName">The program to start.</param>
    /// <param name="arguments">The arguments, each passed as its own value.</param>
    /// <param name="workingDirectory">The directory the program starts in.</param>
    /// <param name="environment">Variables added to the environment of this process; a null value removes one.</param>
    /// <param name="cancellationToken">Cancellation ends the program.</param>
    /// <returns>The exit code and the combined output of the program.</returns>
    /// <exception cref="InvalidOperationException">The program could not be started.</exception>
    public static async Task<TestProcessResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        IReadOnlyDictionary<string, string?> environment,
        CancellationToken cancellationToken
    )
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        foreach (var (name, value) in environment)
        {
            if (value is null)
            {
                startInfo.Environment.Remove(name);
            }
            else
            {
                startInfo.Environment[name] = value;
            }
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"The program {fileName} could not be started.");

        try
        {
            // WHY: Both pipes drain while the program runs; a full pipe would block it.
            var standardOutput = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var standardError = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            return new TestProcessResult(process.ExitCode, await standardOutput + await standardError);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);

            throw;
        }
    }
}

/// <summary>Holds the exit code and the combined output of a finished program.</summary>
/// <param name="ExitCode">The exit code.</param>
/// <param name="Output">The standard output followed by the standard error.</param>
internal sealed record TestProcessResult(
    int ExitCode,
    string Output
);

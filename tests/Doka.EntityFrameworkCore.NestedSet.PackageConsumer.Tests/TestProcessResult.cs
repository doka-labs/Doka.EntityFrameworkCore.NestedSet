namespace Doka.EntityFrameworkCore.NestedSet.PackageConsumer.Tests;

/// <summary>Holds the exit code and the combined output of a finished program.</summary>
/// <param name="ExitCode">The exit code.</param>
/// <param name="Output">The standard output followed by the standard error.</param>
internal sealed record TestProcessResult(
    int ExitCode,
    string Output
);

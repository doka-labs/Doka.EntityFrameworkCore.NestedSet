using Doka.EntityFrameworkCore.NestedSet.Unit.Tests;
using Xunit.MicrosoftTestingPlatform;
using Xunit.Runner.InProc.SystemConsole;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Runs exact private lifecycle controls before runner initialization, or the ordinary test runner.</summary>
internal static class UnitTestProgram
{
    /// <summary>Routes only the two owned-process controls outside the normal test runner.</summary>
    /// <param name="args">The lifecycle arguments or unchanged xUnit command-line arguments.</param>
    /// <returns>The deliberate control status or ordinary test process exit code.</returns>
    public static async Task<int> Main(
        string[] args
    )
    {
        if (args is [OwnedChildProbe.CancellationCommand, "wait"])
        {
            // WHY: This control cannot finish before cancellation on a faster machine. Its parent owns
            // termination, exit observation and stream draining before releasing the native process handle.
            await Task.Delay(Timeout.InfiniteTimeSpan, CancellationToken.None);

            return 0;
        }

        if (args is [OwnedChildProbe.FailureCommand, var marker])
        {
            await Console.Error.WriteLineAsync(marker.AsMemory(), CancellationToken.None);

            return 7;
        }

        // WHY: The same dispatch as the entry point that xUnit generates: dotnet test and the IDE start the test
        // application as a Microsoft Testing Platform server; a direct start uses the xUnit console runner.
        if (args.Any(argument => argument is "--server" or "--internal-msbuild-node"))
        {
            return await TestPlatformTestFramework.RunAsync(args, SelfRegisteredExtensions.AddSelfRegisteredExtensions);
        }

        return await ConsoleRunner.Run(args);
    }
}

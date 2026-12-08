extern alias FileSystemSample;
using FileSystemProgram = FileSystemSample::Doka.EntityFrameworkCore.NestedSet.Samples.FileSystem.Program;

namespace Doka.EntityFrameworkCore.NestedSet.Samples.Tests;

/// <summary>Runs the FileSystem sample in this process through the entry method that Program.Main uses.</summary>
public sealed class FileSystemSampleTests
{
    private const string Completed = "Selected FileSystem scenarios passed.";

    /// <summary>Every scenario passes its own checks on SQLite, and the stored results stay inspectable.</summary>
    [Fact]
    public async Task RunAsync_SqliteAllScenarios_PassesAndRemainsInspectable()
    {
        // Arrange
        using var directory = new SampleDirectory();
        var cancellationToken = TestContext.Current.CancellationToken;

        // Act
        var run = await SampleRun.RunAsync(
            FileSystemProgram.RunAsync,
            ["--provider", "sqlite"],
            directory.Path,
            cancellationToken);

        var inspection = await SampleRun.RunAsync(
            FileSystemProgram.RunAsync,
            ["--provider", "sqlite", "--inspect"],
            directory.Path,
            cancellationToken);

        // Assert
        Assert.True(run.ExitCode == 0, run.Error);
        Assert.Empty(run.Error);
        Assert.Contains("SQLite: ", run.Output, StringComparison.Ordinal);
        Assert.Contains(Completed, run.Output, StringComparison.Ordinal);
        Assert.True(inspection.ExitCode == 0, inspection.Error);
        Assert.Empty(inspection.Error);
    }

    /// <summary>Without options, every scenario passes on the MariaDB server the sample starts itself.</summary>
    [Fact]
    public async Task RunAsync_DefaultRoute_PassesOnTheSampleOwnedMariaDbServer()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;

        // Act
        var run = await SampleRun.RunAsync(FileSystemProgram.RunAsync, [], null, cancellationToken);

        // Assert
        Assert.True(run.ExitCode == 0, run.Error);
        Assert.Empty(run.Error);
        Assert.Contains("Doka MariaDb: ", run.Output, StringComparison.Ordinal);
        Assert.Contains(Completed, run.Output, StringComparison.Ordinal);
    }

    /// <summary>Help prints the usage without touching a database.</summary>
    [Fact]
    public async Task RunAsync_Help_ReturnsWithoutDatabaseAccess()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;

        // Act
        var run = await SampleRun.RunAsync(FileSystemProgram.RunAsync, ["--help"], null, cancellationToken);

        // Assert
        Assert.Equal(0, run.ExitCode);
        Assert.Empty(run.Error);
    }
}

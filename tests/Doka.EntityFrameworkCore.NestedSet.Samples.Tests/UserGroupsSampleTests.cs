extern alias UserGroupsSample;
using UserGroupsProgram = UserGroupsSample::Doka.EntityFrameworkCore.NestedSet.Samples.UserGroups.Program;

namespace Doka.EntityFrameworkCore.NestedSet.Samples.Tests;

/// <summary>Runs the UserGroups sample in this process through the entry method that Program.Main uses.</summary>
public sealed class UserGroupsSampleTests
{
    private const string Completed = "Selected scenarios completed;";

    /// <summary>Every scenario passes its own checks on SQLite, and the stored results stay inspectable.</summary>
    [Fact]
    public async Task RunAsync_SqliteAllScenarios_PassesAndRemainsInspectable()
    {
        // Arrange
        using var directory = new SampleDirectory();
        var cancellationToken = TestContext.Current.CancellationToken;

        // Act
        var run = await SampleRun.RunAsync(
            UserGroupsProgram.RunAsync,
            ["--provider", "sqlite"],
            directory.Path,
            cancellationToken);

        var inspection = await SampleRun.RunAsync(
            UserGroupsProgram.RunAsync,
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
        var run = await SampleRun.RunAsync(UserGroupsProgram.RunAsync, [], null, cancellationToken);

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
        var run = await SampleRun.RunAsync(UserGroupsProgram.RunAsync, ["--help"], null, cancellationToken);

        // Assert
        Assert.Equal(0, run.ExitCode);
        Assert.Empty(run.Error);
    }
}

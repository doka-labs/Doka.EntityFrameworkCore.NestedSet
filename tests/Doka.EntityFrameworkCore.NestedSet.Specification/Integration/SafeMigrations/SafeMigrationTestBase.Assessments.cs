using Doka.EntityFrameworkCore.SafeMigrations;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public abstract partial class SafeMigrationTestBase
{
    /// <summary>
    /// Asserts the server adapter approves all four generated integer checks after inspecting valid rows.
    /// </summary>
    protected static void AssertApplicableIntegerChecks(
        SafeMigrationRunReport report
    )
    {
        var checks = report
            .Assessments
            .Where(assessment => assessment.OperationKind == SafeMigrationOperationKind.EnsureCheckConstraint)
            .ToArray();

        Assert.Equal(4, checks.Length);
        Assert.All(
            checks,
            assessment =>
            {
                Assert.Equal(SafeMigrationObservedState.Missing, assessment.ObservedState);
                Assert.Equal(SafeMigrationAction.Apply, assessment.Action);
                Assert.False(assessment.PostconditionSatisfied);
            });
    }

    /// <summary>Checks one drift assessment inside a complete pending-migration preflight.</summary>
    protected static void AssertRejectedIndexDrift(
        SafeMigrationRunReport report,
        string indexName
    )
    {
        Assert.Equal(SafeMigrationReportStatus.Blocked, report.Status);
        var assessment = Assert.Single(
            report.Assessments,
            candidate => candidate.OperationKind == SafeMigrationOperationKind.EnsureIndex
                && candidate.ObjectName == indexName);

        Assert.Equal(SafeMigrationObservedState.Different, assessment.ObservedState);
        Assert.Equal(SafeMigrationAction.RejectDifferent, assessment.Action);
        Assert.False(assessment.PostconditionSatisfied);
        Assert.Equal("different_reject", assessment.DecisionCode);
    }

    /// <summary>Checks the shared fail-closed decision and each adapter's runtime rejection contract.</summary>
    protected static void AssertRejectedIndexDrift(
        SafeMigrationRunReport report,
        Exception? exception,
        string engine
    )
    {
        Assert.Equal(SafeMigrationReportStatus.Blocked, report.Status);
        var assessment = Assert.Single(report.Assessments);
        Assert.Equal(SafeMigrationObservedState.Different, assessment.ObservedState);
        Assert.Equal(SafeMigrationAction.RejectDifferent, assessment.Action);
        Assert.False(assessment.PostconditionSatisfied);
        Assert.Equal("different_reject", assessment.DecisionCode);

        if (engine == "Sqlite")
        {
            Assert.Equal("classified_different", assessment.AnalysisCode);
            var runtimeException = Assert.IsType<InvalidOperationException>(exception);
            Assert.Contains("analysis=classified_different", runtimeException.Message, StringComparison.Ordinal);
            Assert.Contains("decision=different_reject", runtimeException.Message, StringComparison.Ordinal);
        }
        else if (engine is "MySql" or "MariaDb")
        {
            // WHY: SafeMigrations 10.5 correlates owned runtime guards while retaining the native rejection.
            var runtimeException = Assert.IsType<SafeMigrationExecutionException>(exception);
            Assert.Equal("doka_sm_different", runtimeException.GuardCode);

            var databaseException = Assert.IsType<DbException>(runtimeException.InnerException, exactMatch: false);
            Assert.Contains("doka_sm_different", databaseException.Message, StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            var databaseException = Assert.IsAssignableFrom<DbException>(exception);
            Assert.Contains("doka_sm_different", databaseException.Message, StringComparison.OrdinalIgnoreCase);
        }
    }
}

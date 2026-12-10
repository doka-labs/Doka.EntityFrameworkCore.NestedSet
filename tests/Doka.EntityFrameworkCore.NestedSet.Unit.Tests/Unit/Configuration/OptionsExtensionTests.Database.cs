using System.Diagnostics.CodeAnalysis;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Update;

namespace Doka.EntityFrameworkCore.NestedSet.Tests;

public sealed partial class OptionsExtensionTests
{
    /// <summary>Counts the operations that reached the provider's own database service.</summary>
    private sealed class DatabaseLog
    {
        /// <summary>Gets the number of saves the provider performed.</summary>
        internal int Saves { get; set; }

        /// <summary>Gets the number of query compilations the provider performed.</summary>
        internal int Compilations { get; set; }
    }

    /// <summary>Stands in for a provider-specific database service such as Npgsql's.</summary>
    private sealed class RecordingDatabase : IDatabase
    {
        /// <summary>The affected-entry count every save reports.</summary>
        internal const int SavedEntries = 7;

        private readonly DatabaseLog _log;

        /// <summary>Records into the log shared by every instance of one test.</summary>
        /// <param name="log">The test's operation log.</param>
        public RecordingDatabase(
            DatabaseLog log
        )
        {
            _log = log;
        }

        /// <inheritdoc />
        public int SaveChanges(
            IList<IUpdateEntry> entries
        )
        {
            _log.Saves++;

            return SavedEntries;
        }

        /// <inheritdoc />
        public Task<int> SaveChangesAsync(
            IList<IUpdateEntry> entries,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(SaveChanges(entries));

        /// <inheritdoc />
        public Func<QueryContext, TResult> CompileQuery<TResult>(
            Expression query,
            bool async
        )
        {
            _log.Compilations++;

            return _ => default!;
        }

        /// <inheritdoc />
        [Experimental("EF9100")]
        public Expression<Func<QueryContext, TResult>> CompileQueryExpression<TResult>(
            Expression query,
            bool async
        ) => throw new NotSupportedException("The test provider compiles no query expressions.");
    }

    /// <summary>Supplies the test's context to the database service graph.</summary>
    private sealed class CurrentContext : ICurrentDbContext
    {
        /// <summary>Keeps the context the guard checks before persistence.</summary>
        /// <param name="context">The test's context.</param>
        public CurrentContext(
            DbContext context
        )
        {
            Context = context;
        }

        /// <inheritdoc />
        public DbContext Context { get; }
    }
}

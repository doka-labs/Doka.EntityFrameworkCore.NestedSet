namespace Doka.EntityFrameworkCore.NestedSet.Tests;

/// <summary>Observes on the server that a session waits for a row lock, without relying on elapsed time.</summary>
internal static class ConcurrentCapacityLockWait
{
    /// <summary>Reads the server session identity of a context's open connection.</summary>
    /// <param name="context">The context whose connection is already open.</param>
    /// <param name="engine">The relational engine of the context.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The server's identity of the session.</returns>
    internal static Task<long> ReadSessionAsync(
        DbContext context,
        string engine,
        CancellationToken cancellationToken
    ) => context
        .Database
        .SqlQueryRaw<long>(
            engine switch
            {
                "PostgreSql" => "SELECT CAST(pg_backend_pid() AS bigint) AS \"Value\"",
                "SqlServer" => "SELECT CAST(@@SPID AS bigint) AS Value",
                _ => "SELECT CAST(CONNECTION_ID() AS SIGNED) AS Value",
            })
        .SingleAsync(cancellationToken);

    /// <summary>Waits until the server reports that the session is blocked on a lock held by another session.</summary>
    /// <param name="observer">A context outside both competing transactions.</param>
    /// <param name="engine">The relational engine of the sessions.</param>
    /// <param name="session">The server identity of the session expected to wait.</param>
    /// <param name="cancellationToken">Ends the wait only when the test itself is canceled.</param>
    internal static async Task WaitUntilBlockedAsync(
        DbContext observer,
        string engine,
        long session,
        CancellationToken cancellationToken
    )
    {
        // WHY: Each view reports an actual lock wait of exactly this session. PostgreSQL caches activity statistics
        // per transaction, so the observer reads outside the competing transactions in autocommit mode.
        var statement = engine switch
        {
            "PostgreSql" => "SELECT COUNT(*) AS \"Value\" FROM pg_stat_activity "
                + "WHERE pid = {0} AND wait_event_type = 'Lock'",
            "SqlServer" => "SELECT CAST(COUNT(*) AS bigint) AS Value FROM sys.dm_exec_requests "
                + "WHERE session_id = {0} AND blocking_session_id <> 0",

            // WHY: On MySQL 9.7 information_schema.INNODB_TRX fails with "Cannot convert string ... from utf8mb4 to
            // utf8mb3" while a concurrent statement carries binary parameters. MySQL reports the same waits in
            // performance_schema.data_lock_waits; MariaDB has no such table and keeps INNODB_TRX.
            // https://dev.mysql.com/doc/refman/9.7/en/performance-schema-data-lock-waits-table.html
            "MySql" => "SELECT COUNT(*) AS Value FROM performance_schema.data_lock_waits w "
                + "JOIN performance_schema.threads t ON t.THREAD_ID = w.REQUESTING_THREAD_ID "
                + "WHERE t.PROCESSLIST_ID = {0}",
            _ => "SELECT COUNT(*) AS Value FROM information_schema.INNODB_TRX "
                + "WHERE trx_mysql_thread_id = {0} AND trx_state = 'LOCK WAIT'",
        };

        while (await observer
                .Database
                .SqlQueryRaw<long>(statement, session)
                .SingleAsync(cancellationToken)
            == 0)
        {
            // WHY: The interval only spaces the polls; the wait ends on the server's report, never on elapsed time.
            await Task.Delay(TimeSpan.FromMilliseconds(10), cancellationToken);
        }
    }
}

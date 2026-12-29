using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Database.CouchbaseLite.Transactions;
using CblDatabase = Couchbase.Lite.Database;

namespace SkyCD.Database.CouchbaseLite;

/// <summary>Coordinates queries and batches using the same Couchbase Lite database handle.</summary>
/// <remarks>
/// LiteCore can deadlock when a query on one thread overlaps a native batch on another thread. Callers must
/// use the gate for database access, including executing and consuming query results. Gated calls inside an
/// asynchronous transaction run on its batch thread. Other gated calls wait for the batch to finish.
/// </remarks>
public static class DatabaseGate
{
    private static readonly ConditionalWeakTable<CblDatabase, object> Gates = new();
    private static readonly AsyncLocal<TransactionDispatcher?> ActiveTransaction = new();

    /// <summary>Runs <paramref name="action"/> with exclusive access to <paramref name="database"/>.</summary>
    public static void Run(CblDatabase database, Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        Run(database, () =>
        {
            action();
            return true;
        });
    }

    /// <summary>Runs <paramref name="read"/> with exclusive access to <paramref name="database"/>.</summary>
    public static T Run<T>(CblDatabase database, Func<T> read)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(read);

        if (ActiveTransaction.Value is { } transaction && ReferenceEquals(transaction.Database, database))
            return transaction.Run(read);

        lock (Gates.GetOrCreateValue(database))
        {
            return read();
        }
    }

    /// <summary>Opens a gated batch or joins the active asynchronous transaction for this handle.</summary>
    public static void InBatch(CblDatabase database, Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (ActiveTransaction.Value is { } transaction && ReferenceEquals(transaction.Database, database))
        {
            Run(database, action);
            return;
        }

        Run(database, () => database.InBatch(action));
    }

    /// <summary>Executes an asynchronous callback in one Couchbase Lite batch.</summary>
    /// <remarks>
    /// Await all callback work and execute database operations through the gate, including operations after
    /// an await. Use the same database handle throughout. A callback failure or cancellation before commit
    /// aborts the batch. Nested asynchronous transactions are unsupported.
    /// </remarks>
    public static Task<TResult> InTransactionAsync<TResult>(CblDatabase database,
        Func<CancellationToken, Task<TResult>> operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(operation);
        if (ActiveTransaction.Value is not null)
            throw new InvalidOperationException("Nested Couchbase Lite transactions are not supported.");

        return Task.Factory.StartNew(() => Run(database, () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var transaction = new TransactionDispatcher(database);
            ActiveTransaction.Value = transaction;
            try
            {
                TResult result = default!;
                database.InBatch(() => result = transaction.RunCallback(operation, cancellationToken));
                return result;
            }
            finally
            {
                ActiveTransaction.Value = null;
            }
        }), cancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }
}

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using CblDatabase = Couchbase.Lite.Database;

namespace SkyCD.Database.CouchbaseLite.Transactions;

/// <summary>Keeps Couchbase operations on the thread that opened the native batch.</summary>
internal sealed class TransactionDispatcher(CblDatabase database) : IDisposable
{
    private readonly int ownerThread = Environment.CurrentManagedThreadId;
    private readonly BlockingCollection<Action> requests = new();

    internal CblDatabase Database { get; } = database;

    internal TResult Run<TResult>(Func<TResult> operation)
    {
        if (Environment.CurrentManagedThreadId == ownerThread)
            return operation();

        var result = new TaskCompletionSource<TResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        requests.Add(() =>
        {
            try
            {
                result.SetResult(operation());
            }
            catch (Exception exception)
            {
                result.SetException(exception);
            }
        });

        return result.Task.GetAwaiter().GetResult();
    }

    internal TResult RunCallback<TResult>(Func<CancellationToken, Task<TResult>> operation,
        CancellationToken cancellationToken)
    {
        var callback = operation(cancellationToken);
        var closeQueue = callback.ContinueWith(_ => requests.CompleteAdding(), CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);

        foreach (var request in requests.GetConsumingEnumerable())
            request();

        closeQueue.GetAwaiter().GetResult();
        var result = callback.GetAwaiter().GetResult();
        cancellationToken.ThrowIfCancellationRequested();
        return result;
    }

    public void Dispose() => requests.Dispose();
}

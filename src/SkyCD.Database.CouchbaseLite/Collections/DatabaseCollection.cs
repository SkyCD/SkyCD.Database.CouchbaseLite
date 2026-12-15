using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Couchbase.Lite;
using CblDatabase = Couchbase.Lite.Database;

namespace SkyCD.Database.CouchbaseLite.Collections;

internal sealed class DatabaseCollection : IDictionary<string, CblDatabase>
{
    private readonly ConcurrentDictionary<string, CblDatabase> inner = new();

    public ICollection<string> Keys => inner.Keys;
    public ICollection<CblDatabase> Values => inner.Values;
    public int Count => inner.Count;
    public bool IsReadOnly => false;

    public void Clear()
    {
        foreach (var key in Keys.ToArray())
        {
            Remove(key);
        }
    }

    public CblDatabase this[string key]
    {
        get => inner[key];
        set => inner[key] = value;
    }

    public void Add(string databaseName, DatabaseConfiguration configuration)
    {
        Add(databaseName, new CblDatabase(databaseName, configuration));
    }

    public void Add(string databaseName, CblDatabase database)
    {
        var fullDirectoryPath = Path.GetFullPath(database.Config.Directory);

        Directory.CreateDirectory(fullDirectoryPath);
        inner.TryAdd(databaseName, database);
    }

    public bool ContainsKey(string key)
    {
        return inner.ContainsKey(key);
    }

    public bool Remove(string key)
    {
        // Removing the entry is the only signal that the collection stops owning the native database, so the
        // handle has to be released here; leaving it to the finalizer can outlive a deleted database directory.
        if (!inner.TryRemove(key, out var database))
        {
            return false;
        }

        database.Dispose();
        return true;
    }

    public bool TryGetValue(string key, out CblDatabase value)
    {
        var found = inner.TryGetValue(key, out var database);
        value = database!;
        return found;
    }

    public void Add(KeyValuePair<string, CblDatabase> item)
    {
        Add(item.Key, item.Value);
    }

    public bool Contains(KeyValuePair<string, CblDatabase> item)
    {
        return ((ICollection<KeyValuePair<string, CblDatabase>>)inner).Contains(item);
    }

    public void CopyTo(KeyValuePair<string, CblDatabase>[] array, int arrayIndex)
    {
        ((ICollection<KeyValuePair<string, CblDatabase>>)inner).CopyTo(array, arrayIndex);
    }

    public bool Remove(KeyValuePair<string, CblDatabase> item)
    {
        return ((ICollection<KeyValuePair<string, CblDatabase>>)inner).Remove(item);
    }

    public IEnumerator<KeyValuePair<string, CblDatabase>> GetEnumerator()
    {
        return inner.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}
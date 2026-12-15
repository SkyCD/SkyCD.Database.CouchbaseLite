using System;
using System.Reflection;
using SkyCD.Database.CouchbaseLite.Attributes;
using SkyCD.Database.CouchbaseLite.Collections;
using SkyCD.Database.CouchbaseLite.Exceptions;
using CblDatabase = Couchbase.Lite.Database;
using CblDatabaseConfiguration = Couchbase.Lite.DatabaseConfiguration;

namespace SkyCD.Database.CouchbaseLite;

public class DatabaseManager : IDisposable
{
    private const string DefaultConnectionKey = "default";
    private readonly DatabaseCollection localDatabases = new();

    internal DatabaseCollection DatabasesCollection => localDatabases;

    public CblDatabase Connect(string databaseName, CblDatabaseConfiguration configuration)
    {
        localDatabases.Add(databaseName, configuration);

        return localDatabases[databaseName];
    }

    public CblDatabase this[string key]
    {
        get => localDatabases[key];
        set => localDatabases[key] = value;
    }

    public CblDatabase GetDatabase(string connectionKey = DefaultConnectionKey)
    {
        return localDatabases[connectionKey];
    }

    public CblDatabase Connect(string databaseName, string directoryPath)
    {
        localDatabases.Add(databaseName, new CblDatabaseConfiguration
        {
            Directory = directoryPath
        });

        return localDatabases[databaseName];
    }

    public bool Disconnect(string databaseName)
    {
        return localDatabases.Remove(databaseName);
    }

    public CblDatabase GetFor<TDocument>()
        where TDocument : class
    {
        return GetFor(typeof(TDocument));
    }

    public CblDatabase GetFor(Type documentType)
    {
        ArgumentNullException.ThrowIfNull(documentType);

        var mapping = documentType.GetCustomAttribute<CouchbaseDocument>()
                      ?? throw new CouchbaseDocumentAttributeMissingException(documentType);

        var connectionKey = string.IsNullOrWhiteSpace(mapping.Database) ? "default" : mapping.Database;
        return GetDatabase(connectionKey);
    }

    public void Dispose()
    {
        localDatabases.Clear();
    }
}
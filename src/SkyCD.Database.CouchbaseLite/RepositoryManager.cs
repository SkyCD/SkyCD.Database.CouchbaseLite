using System;
using Microsoft.Extensions.Logging;
using SkyCD.Database.CouchbaseLite.Repository;
using RepoCollection = SkyCD.Database.CouchbaseLite.Collections.RepositoryCollection;

namespace SkyCD.Database.CouchbaseLite;

public class RepositoryManager
{
    private readonly RepoCollection repositories;

    public RepositoryManager(DatabaseManager databaseManager, ILoggerFactory? loggerFactory = null)
    {
        ArgumentNullException.ThrowIfNull(databaseManager);
        repositories = new RepoCollection(databaseManager.DatabasesCollection, loggerFactory);
    }

    public IRepository<TDocument> For<TDocument>()
        where TDocument : class, new()
    {
        return (IRepository<TDocument>)For(typeof(TDocument));
    }

    internal object For(Type documentType)
    {
        return repositories.GetOrAdd(documentType);
    }
}
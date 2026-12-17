using System;
using Microsoft.Extensions.Logging;
using SkyCD.Database.CouchbaseLite.Repository;
using RepoCollection = SkyCD.Database.CouchbaseLite.Collections.RepositoryCollection;

namespace SkyCD.Database.CouchbaseLite;

public class RepositoryManager
{
    private readonly RepoCollection repositories;

    public RepositoryManager(DatabaseManager databaseManager, ILoggerFactory? loggerFactory = null)
        : this(databaseManager, loggerFactory, null)
    {
    }

    /// <summary>Creates a repository manager with a resolver for its mapped collection names.</summary>
    /// <remarks>The resolver receives the document type and the name declared on its mapping attribute.</remarks>
    public RepositoryManager(DatabaseManager databaseManager, ILoggerFactory? loggerFactory,
        Func<Type, string, string>? collectionNameResolver)
    {
        ArgumentNullException.ThrowIfNull(databaseManager);
        repositories = new RepoCollection(databaseManager.DatabasesCollection, loggerFactory, collectionNameResolver);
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
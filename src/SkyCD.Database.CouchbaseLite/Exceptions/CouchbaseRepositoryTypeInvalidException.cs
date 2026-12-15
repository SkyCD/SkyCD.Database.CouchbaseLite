using System;
using SkyCD.Database.CouchbaseLite.Repository;

namespace SkyCD.Database.CouchbaseLite.Exceptions;

public sealed class CouchbaseRepositoryTypeInvalidException()
    : ArgumentException("Repository type must implement IRepository<TDocument>.", "repositoryType");
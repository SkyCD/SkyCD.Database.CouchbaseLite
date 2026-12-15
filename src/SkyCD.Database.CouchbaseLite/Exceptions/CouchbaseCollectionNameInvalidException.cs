using System;

namespace SkyCD.Database.CouchbaseLite.Exceptions;

public sealed class CouchbaseCollectionNameInvalidException()
    : ArgumentException("Collection name cannot be null or whitespace.", "collectionName");
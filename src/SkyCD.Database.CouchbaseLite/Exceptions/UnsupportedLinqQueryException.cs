using System;

namespace SkyCD.Database.CouchbaseLite.Exceptions;

public sealed class UnsupportedLinqQueryException(string operation)
    : NotSupportedException($"The LINQ query does not support {operation}.");

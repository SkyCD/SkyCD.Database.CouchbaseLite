using System;
using System.Reflection;
using SkyCD.Database.CouchbaseLite.Exceptions;

namespace SkyCD.Database.CouchbaseLite.Queries;

/// <summary>Maps LINQ expressions to the representation stored in a Couchbase Lite document.</summary>
public sealed class LinqQueryOptions
{
    /// <summary>Maps a record property to its stored field names. By default the CLR property name is used.</summary>
    public Func<PropertyInfo, LinqQueryField>? MapField { get; init; }

    /// <summary>Overrides conversion of a non-null comparison value. Return null to use the default conversion.</summary>
    public Func<object, object?>? ConvertValue { get; init; }

    /// <summary>Provides an optional regular expression that matches alternate stored values for equality.</summary>
    public Func<Type, object, string?>? GetEqualityPattern { get; init; }

    /// <summary>Creates the exception for an unsupported expression.</summary>
    public Func<string, NotSupportedException>? CreateUnsupportedException { get; init; }

    internal NotSupportedException Unsupported(string operation) =>
        CreateUnsupportedException?.Invoke(operation) ?? new UnsupportedLinqQueryException(operation);
}

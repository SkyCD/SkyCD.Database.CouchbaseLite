namespace SkyCD.Database.CouchbaseLite.Queries;

/// <summary>Names a stored field and an optional fallback used when the primary field is missing or null.</summary>
public readonly record struct LinqQueryField(string Name, string? FallbackName = null);

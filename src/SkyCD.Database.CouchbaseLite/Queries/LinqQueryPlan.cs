using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Couchbase.Lite;
using IQuery = Couchbase.Lite.Query.IQuery;

namespace SkyCD.Database.CouchbaseLite.Queries;

/// <summary>Translates a LINQ query over one document collection into a parameterized SQL++ query.</summary>
public sealed class LinqQueryPlan
{
    private readonly Type recordType;
    private readonly string defaultOrder;
    private readonly LinqQueryOptions options;
    private readonly LinqQueryTranslation translation;
    private readonly List<string> filters = [];
    private readonly List<string> sortKeys = [];
    private int activeSortKeys;

    private LinqQueryPlan(Type recordType, string defaultOrder, LinqQueryOptions options)
    {
        this.recordType = recordType;
        this.defaultOrder = defaultOrder;
        this.options = options;
        translation = new LinqQueryTranslation(recordType, options);
    }

    public long Offset { get; private set; }
    public int? Limit { get; private set; }
    public string? Projection { get; private set; }
    public Type? ProjectionType { get; private set; }

    public void RestrictToFirst() => Limit = Math.Min(Limit ?? 1, 1);

    public static LinqQueryPlan Parse(Expression expression, Type recordType, Func<ConstantExpression, bool> isQueryRoot,
        LinqQueryOptions? options = null, string defaultOrder = "META(doc).id ASC")
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(recordType);
        ArgumentNullException.ThrowIfNull(isQueryRoot);
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultOrder);
        var plan = new LinqQueryPlan(recordType, defaultOrder, options ?? new LinqQueryOptions());
        plan.Read(expression, isQueryRoot);
        return plan;
    }

    public void AddFilter(LambdaExpression predicate)
    {
        RequireUnpagedRecords();
        filters.Add(translation.TranslateFilter(predicate));
    }

    /// <summary>
    /// Creates a query using a trusted SQL++ selection. Set <paramref name="ordered"/> to false
    /// for aggregates that account for <see cref="Offset"/> and <see cref="Limit"/> separately.
    /// </summary>
    public IQuery CreateQuery(Collection collection, string selection, bool ordered)
    {
        var scope = QuoteIdentifier(collection.Scope.Name);
        var name = QuoteIdentifier(collection.Name);
        var where = filters.Count == 0 ? "" : $" WHERE {string.Join(" AND ", filters)}";
        var order = ordered ? $" ORDER BY {string.Join(", ", sortKeys.Append(defaultOrder))}" : "";
        var parameters = translation.Parameters;
        var paging = "";
        if (ordered && Limit is { } count)
        {
            parameters.SetInt("pageSize", count);
            paging = " LIMIT $pageSize";
        }

        if (ordered && Offset > 0)
        {
            parameters.SetLong("pageStart", Offset);
            paging += " OFFSET $pageStart";
        }

        var query = collection.Database.CreateQuery($"SELECT {selection} FROM {scope}.{name} AS doc{where}{order}{paging}");
        query.Parameters = parameters;
        return query;
    }

    private void Read(Expression expression, Func<ConstantExpression, bool> isQueryRoot)
    {
        if (expression is ConstantExpression root && isQueryRoot(root))
        {
            return;
        }

        if (expression is not MethodCallExpression call || call.Method.DeclaringType != typeof(Queryable)
            || call.Arguments.Count != 2)
        {
            throw options.Unsupported("this LINQ expression");
        }

        Read(call.Arguments[0], isQueryRoot);
        var argument = call.Arguments[1];
        switch (call.Method.Name)
        {
            case nameof(Queryable.Where):
                AddFilter(ReadLambda(argument));
                break;
            case nameof(Queryable.OrderBy):
            case nameof(Queryable.OrderByDescending):
                AddSort(ReadLambda(argument), call.Method.Name == nameof(Queryable.OrderByDescending), secondary: false);
                break;
            case nameof(Queryable.ThenBy):
            case nameof(Queryable.ThenByDescending):
                AddSort(ReadLambda(argument), call.Method.Name == nameof(Queryable.ThenByDescending), secondary: true);
                break;
            case nameof(Queryable.Skip) when argument is ConstantExpression { Value: int skip }:
                Skip(skip);
                break;
            case nameof(Queryable.Take) when argument is ConstantExpression { Value: int take }:
                Limit = Math.Min(Limit ?? int.MaxValue, Math.Max(0, take));
                break;
            case nameof(Queryable.Select):
                Select(ReadLambda(argument));
                break;
            default:
                throw options.Unsupported($"the LINQ operator '{call.Method.Name}'");
        }
    }

    public LambdaExpression ReadLambda(Expression expression) =>
        expression is UnaryExpression { NodeType: ExpressionType.Quote, Operand: LambdaExpression lambda }
            ? lambda
            : throw options.Unsupported("this LINQ argument");

    private void AddSort(LambdaExpression selector, bool descending, bool secondary)
    {
        RequireUnpagedRecords();
        if (secondary && sortKeys.Count == 0)
        {
            throw options.Unsupported("ThenBy without a primary sort key");
        }

        var key = translation.TranslateSort(selector);
        if (!secondary)
        {
            activeSortKeys = 0;
        }

        sortKeys.Insert(activeSortKeys++, key + (descending ? " DESC" : " ASC"));
    }

    private void Select(LambdaExpression selector)
    {
        if (Projection is not null || selector.Parameters.Count != 1
            || selector.Parameters[0].Type != recordType)
        {
            throw options.Unsupported("this projection");
        }

        if (selector.Body != selector.Parameters[0])
        {
            Projection = translation.TranslateSort(selector);
            ProjectionType = selector.ReturnType;
        }
    }

    private void Skip(int count)
    {
        count = Math.Max(0, count);
        Offset += Limit is { } remaining ? Math.Min(remaining, count) : count;
        if (Limit is { } previous)
        {
            Limit = Math.Max(0, previous - count);
        }
    }

    private void RequireUnpagedRecords()
    {
        if (Offset > 0 || Limit.HasValue || Projection is not null)
        {
            throw options.Unsupported("filtering or sorting after paging or projection");
        }
    }

    internal static string QuoteIdentifier(string value) => "`" + value.Replace("`", "``", StringComparison.Ordinal) + "`";
}

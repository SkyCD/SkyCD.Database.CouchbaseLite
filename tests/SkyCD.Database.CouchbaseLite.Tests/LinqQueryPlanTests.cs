using System;
using System.IO;
using System.Linq;
using Couchbase.Lite;
using SkyCD.Database.CouchbaseLite.Exceptions;
using SkyCD.Database.CouchbaseLite.Queries;
using Xunit;
using CblDatabase = Couchbase.Lite.Database;

namespace SkyCD.Database.CouchbaseLite.Tests;

public sealed class LinqQueryPlanTests
{
    [Fact]
    public void QueryUsesMappedFieldsAndBoundValuesInCouchbaseLite()
    {
        var workspace = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            $".couchbaselite-query-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(workspace);
        try
        {
            using var database = new CblDatabase("queries", new DatabaseConfiguration { Directory = workspace });
            using var collection = database.CreateCollection("records", "test");
            Save(collection, "a", """{"storedName":"literal ' value","Rank":3}""");
            Save(collection, "b", """{"Name":"legacy","Rank":2}""");
            Save(collection, "c", """{"storedName":"other","Rank":1}""");

            var root = Array.Empty<Record>().AsQueryable();
            var name = "LITERAL ' VALUE";
            var expression = root.Where(record => record.Name == name)
                .OrderBy(record => record.Rank).Skip(1).Take(1).Select(record => record.Rank);
            var plan = LinqQueryPlan.Parse(expression.Expression, typeof(Record),
                constant => ReferenceEquals(constant.Value, root), new LinqQueryOptions
                {
                    MapField = property => property.Name == nameof(Record.Name)
                        ? new LinqQueryField("storedName", property.Name)
                        : new LinqQueryField(property.Name),
                    ConvertValue = value => value is string text ? text.ToLowerInvariant() : null,
                    GetEqualityPattern = (_, _) => "^legacy$"
                });

            Assert.Equal(typeof(int), plan.ProjectionType);
            using var query = plan.CreateQuery(collection, $"{plan.Projection} AS result", ordered: true);
            using var rows = query.Execute();
            Assert.Equal(3, Assert.Single(rows).GetInt("result"));
        }
        finally
        {
            Directory.Delete(workspace, recursive: true);
        }
    }

    [Fact]
    public void QueryRejectsUnsupportedPredicatesAndForeignRoots()
    {
        var root = Array.Empty<Record>().AsQueryable();
        var query = root.Where(record => record.Name.StartsWith("x"));
        Assert.Throws<UnsupportedLinqQueryException>(() => LinqQueryPlan.Parse(query.Expression, typeof(Record),
            constant => ReferenceEquals(constant.Value, root)));
        Assert.Throws<UnsupportedLinqQueryException>(() => LinqQueryPlan.Parse(root.Expression, typeof(Record),
            _ => false));
    }

    private static void Save(Collection collection, string id, string json)
    {
        using var document = new MutableDocument(id);
        document.SetJSON(json);
        collection.Save(document);
    }

    private sealed record Record(string Name, int Rank);
}

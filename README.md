# SkyCD.Database.CouchbaseLite

[![CI](https://github.com/SkyCD/SkyCD.Database.CouchbaseLite/actions/workflows/ci.yml/badge.svg)](https://github.com/SkyCD/SkyCD.Database.CouchbaseLite/actions/workflows/ci.yml)

A .NET 10 library for mapping C# objects to Couchbase Lite documents. It provides
typed CRUD repositories and optional parent/child queries through
`TreeRepository<T>`. The application owns the database directory and the
lifetime of `DatabaseManager`.

Build a local NuGet package with `dotnet pack -c Release -o artifacts`.
From your application, install it with
`dotnet add package SkyCD.Database.CouchbaseLite --version 0.1.0 --source /path/to/artifacts`.

```csharp
using SkyCD.Database.CouchbaseLite;
using SkyCD.Database.CouchbaseLite.Attributes;

var directory = Path.GetFullPath("data");
Directory.CreateDirectory(directory);

using var databases = new DatabaseManager();
databases.Connect("default", directory);

var notes = new RepositoryManager(databases).For<Note>();
notes.Save("first", new Note { Id = "first", Text = "Hello" });
Console.WriteLine(notes.Get("first")?.Text);

[CouchbaseDocument("notes")]
public sealed class Note
{
    [Id]
    public string Id { get; set; } = "";

    public string Text { get; set; } = "";
}
```

The NuGet package depends on Couchbase Lite, which supplies the native database
runtime for supported platforms. Run the test suite with `dotnet test`.

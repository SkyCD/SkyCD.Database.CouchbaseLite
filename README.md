[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Database.CouchbaseLite?style=flat-square&label=license&color=blue&logo=opensourceinitiative&logoColor=white)](https://github.com/SkyCD/SkyCD.Database.CouchbaseLite/blob/main/LICENSE)
[![Release](https://img.shields.io/github/v/tag/SkyCD/SkyCD.Database.CouchbaseLite?style=flat-square&sort=semver&logo=github&logoColor=white&label=release&color=brightgreen)](https://github.com/SkyCD/SkyCD.Database.CouchbaseLite/releases)
[![Build](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Database.CouchbaseLite/ci.yml?style=flat-square&branch=main&logo=github&logoColor=white&label=build)](https://github.com/SkyCD/SkyCD.Database.CouchbaseLite/actions/workflows/ci.yml?branch=main)
[![NuGet downloads](https://img.shields.io/nuget/dt/SkyCD.Database.CouchbaseLite?style=flat-square&logo=nuget&logoColor=white&label=NuGet%20downloads)](https://www.nuget.org/packages/SkyCD.Database.CouchbaseLite)
[![.NET](https://img.shields.io/badge/dynamic/xml?url=https%3A%2F%2Fraw.githubusercontent.com%2FSkyCD%2FSkyCD.Database.CouchbaseLite%2Fmain%2Fsrc%2FSkyCD.Database.CouchbaseLite%2FSkyCD.Database.CouchbaseLite.csproj&query=%2F%2FTargetFramework%5B1%5D&label=.NET&color=512BD4&logo=dotnet&logoColor=white)](https://learn.microsoft.com/en-us/dotnet/core/versions/)

# SkyCD.Database.CouchbaseLite

This library stores an application's catalog, its items, the notes attached to them and the folders that group them, in an embedded [Couchbase Lite](https://github.com/couchbase/couchbase-lite-net) database that lives in an ordinary folder on the user's own computer. You annotate your own model classes with the attributes this package defines, ask a RepositoryManager for the repository of a type, and get typed reads, writes, queries and batch transactions: the library opens the database, turns each object into a document and back, and serializes access so a batch write and a concurrent query cannot deadlock a reader. There is no server and no service to install, so the folder can be copied, backed up, or moved beside the collection it describes.

## Why this library?

- Attribute mapping instead of hand-written document code. \[CouchbaseDocument\], \[Id\], \[ParentId\] and \[CouchbaseTransient\] describe the class and reflection reads them at run time (Mapping/DocumentMappingExtensions.cs, Decorators/MutableDictionaryDecorator.cs), so changing a model needs no code to regenerate.
- The deadlock is handled for you. DatabaseGate takes one lock per Couchbase.Lite.Database, because an open InBatch transaction and a concurrent query otherwise block both threads inside [LiteCore](https://github.com/couchbase/couchbase-lite-core) forever; DatabaseGate.InBatch and DatabaseGate.Run are re-entrant on one thread.
- It stands alone. The project references no host application, no plugin SDK and no UI framework, and logging is optional: RepositoryManager takes an ILoggerFactory, and repositories fall back to NullLogger.Instance without one.

## Installation

### From NuGet.org

The package is published to [NuGet.org](https://www.nuget.org/packages/SkyCD.Database.CouchbaseLite) through Trusted Publishing.

```sh
dotnet add package SkyCD.Database.CouchbaseLite --version 0.3.0
```

The installed package brings two dependencies, named in src/SkyCD.Database.CouchbaseLite/SkyCD.Database.CouchbaseLite.csproj: Couchbase.Lite 4.1.3, which supplies the native LiteCore runtime through Couchbase.Lite.Support.NetDesktop, and Microsoft.Extensions.Logging.Abstractions 11.0.0.

### From source

The repository commits lock files and has no submodule or native build tool:

```powershell
git clone https://github.com/SkyCD/SkyCD.Database.CouchbaseLite.git
cd SkyCD.Database.CouchbaseLite
dotnet restore SkyCD.Database.CouchbaseLite.slnx --locked-mode
dotnet pack src/SkyCD.Database.CouchbaseLite -c Release -o artifacts
dotnet nuget add source "$PWD/artifacts" --name skycd-local
```

## Usage

A document is a plain class with a parameterless constructor and the mapping attributes, and a repository comes from RepositoryManager.For\<T\>().

```csharp
using System.IO;
using SkyCD.Database.CouchbaseLite;
using SkyCD.Database.CouchbaseLite.Attributes;

[CouchbaseDocument("notes")]
public sealed class Note
{
    [Id] public string Id { get; set; } = string.Empty;

    public string Text { get; set; } = string.Empty;
}

using var databases = new DatabaseManager();
databases.Connect("default", Path.GetFullPath("catalog-data"));

var notes = new RepositoryManager(databases).For<Note>();
notes.Save("first", new Note { Id = "first", Text = "Hello" });
var loaded = notes.Get("first");            // Note?
var all = notes.GetAll();                   // IReadOnlyList<Note>
var draft = notes.GetOrCreate("second");    // Note, not written to storage
```

- A missing id gives null from Get and false from Delete. GetOrCreate returns an unsaved instance with the id written into the \[Id\] property, and an id that is null or whitespace throws ArgumentException.
- A type without \[CouchbaseDocument\] throws CouchbaseDocumentAttributeMissingException.
- Conversions use CultureInfo.InvariantCulture; enums are stored by name and read back case-insensitively, and a scalar string still hydrates a newer type that has a writable string Name.
- The mapping extensions behind the repositories are public too, so a document can be written as a MutableDocument and read back with FromDocument\<T\> without a repository.
- The caller owns the directory and the lifetime of DatabaseManager: Dispose closes every database it holds, Disconnect closes one, and the native handle is released there, which lets the folder be deleted afterwards.

### Tree repositories

A document mapped to TreeRepository\<T\> gains folder lookups. The parent property is indexed as idx\_tree\_parent\_\<collection\> using the lower-cased collection name, and the whole-collection read is cached.

```csharp
using SkyCD.Database.CouchbaseLite.Repository;

[CouchbaseDocument("entries", typeof(TreeRepository<Entry>))]
public sealed class Entry
{
    [Id] public string Id { get; set; } = string.Empty;

    [ParentId] public string? ParentId { get; set; }

    public string Title { get; set; } = string.Empty;

    [CouchbaseTransient] public int ChildCount { get; set; }
}

var entries = (TreeRepository<Entry>)new RepositoryManager(databases).For<Entry>();
entries.Save("disc", new Entry { Id = "disc", Title = "Disc one" });
entries.Save("track", new Entry { Id = "track", ParentId = "disc", Title = "Track 1" });

var roots = entries.GetRoots();                  // no parent or an empty one
var children = entries.GetChildrenOf("disc");    // one indexed query
var subtree = entries.GetDescendantsOf("disc");  // walks the cached snapshot
var indexed = entries.IsParentIndexAvailable;
```

- GetRoots returns records with no parent or an empty one, GetChildrenOf runs one indexed query, and GetDescendantsOf walks the cached snapshot.
- GetAll hands back the same cached list until a Save, an InvalidateSnapshot call or a collection change clears it, so treat it as read-only.
- Repository instances are cached per document type, and every call takes the per-database gate, which a batch started on the same thread may re-enter.

## Testing & Quality

CI (.github/workflows/ci.yml, display name CI) runs, in order:

```sh
dotnet restore SkyCD.Database.CouchbaseLite.slnx --locked-mode
dotnet format SkyCD.Database.CouchbaseLite.slnx --verify-no-changes --no-restore --verbosity minimal
dotnet build SkyCD.Database.CouchbaseLite.slnx --configuration Release --no-restore
dotnet test SkyCD.Database.CouchbaseLite.slnx --configuration Release --no-build
dotnet pack src/SkyCD.Database.CouchbaseLite --configuration Release --no-build --output artifacts
```

The verify job runs on Linux, Windows and macOS ARM64, with setup-dotnet v6 installing the .NET SDK version the workflow pins; there is no global.json. Tests are xUnit 2.9.3 with Microsoft.NET.Test.Sdk 18.11.0 and coverlet.collector 10.1.0, and amount to 16 \[Fact\] cases in one file, tests/SkyCD.Database.CouchbaseLite.Tests/CouchbaseContractsTests.cs. Those tests open real databases under \~/.couchbaselite-tests-\<guid\> and delete that workspace in Dispose, so the native LiteCore library has to be loadable. The workflow installs nothing extra: Couchbase.Lite brings it through Couchbase.Lite.Support.NetDesktop, which carries runtimes/linux-x64/native/libLiteCore.so plus the Windows and macOS binaries. The package step uploads artifacts/\*.nupkg with if-no-files-found: error, and a v\* tag pushes a publish job that downloads that artifact and pushes it to NuGet.org using Trusted Publishing. The workflow verifies the tag against the package version and has no SBOM gate, and there is no Directory.Build.props, so warnings are not errors; Nullable and ImplicitUsings come from the project file, as do the pinned Couchbase.Lite 4.1.3 and Microsoft.Extensions.Logging.Abstractions 11.0.0 versions and the InternalsVisibleTo entry for the test assembly.

## Contributing

- Report a bug at https://github.com/SkyCD/SkyCD.Database.CouchbaseLite/issues/new with the package version, the operating system, and a minimal repro. Symptoms inside the SkyCD app belong in https://github.com/SkyCD/SkyCD/issues, because the host owns the database directory and the DatabaseManager lifetime.
- Fix something: open an issue first if none covers it, then branch from main as \<issue\>-\<short-slug\>, one issue per branch.
- Commit messages begin with \[\<issue-number\>\], for example \[12\] Keep the parent index name lowercase.
- Pull requests target main, start with Fixes #\<issue-number\>: \<issue title\>, and list the commands from ## Testing & Quality that you ran locally.
- Before committing, run dotnet format SkyCD.Database.CouchbaseLite.slnx --verify-no-changes.

This repository is under the BSD-2-Clause license in LICENSE.

## Third-party licenses

| Component | Role here | License | Upstream |
| --- | --- | --- | --- |
| [Couchbase.Lite](https://github.com/couchbase/couchbase-lite-net) | managed document, collection, and query API | Apache-2.0, per the upstream LICENSE | couchbase/couchbase-lite-net |
| [LiteCore](https://github.com/couchbase/couchbase-lite-core) | native engine under runtimes/\*/native in Couchbase.Lite.Support.NetDesktop | Couchbase Business Source License 1.1, licenses/BSL-Couchbase.txt | couchbase/couchbase-lite-core |
| [Microsoft.Extensions.Logging.Abstractions](https://github.com/dotnet/dotnet) | optional logging facade | MIT, per the package license expression | dotnet/dotnet |

LiteCore carries the terms a redistributor has to read. licenses/BSL-Couchbase.txt in that repository names Couchbase Lite as the Licensed Work, states the license is not an open-source license, and grants production use only while you neither distribute a derivative of it on a commercial basis nor link it into or include it in a product distributed for a fee or on a commercial or other for-profit basis. Every copy must conspicuously display the license, and the grant converts to Apache-2.0 on the stated change date.

Couchbase publishes [release notices](https://packages.couchbase.com/releases/couchbase-lite-net/4.1.3/couchbase-lite-net-4.1.3-notices.txt) for the native build, which list SQLite and SQLiteCpp, zlib, jsonsl, libb64, libstemmer, ICU, sockpp, and mbed TLS offered as Apache-2.0 or GPL-2.0-or-later at the licensee's choice. Two gaps are worth naming: the LICENSE.txt packed inside the Couchbase NuGet packages is a build placeholder rather than a license text, so that metadata declares no SPDX expression, and this repository ships no THIRD-PARTY-NOTICES.txt, so a redistributor passes the upstream notices on. The transitive runtime packages [SerialQueue](https://github.com/borland/SerialQueue) and Microsoft.Extensions.DependencyInjection are MIT per their own package metadata.

## Asynchronous transactions

`DatabaseGate.InTransactionAsync` runs an awaited callback in one Couchbase Lite batch. Use the same
database handle and call `DatabaseGate.Run` for direct document and query operations. The repositories
already use the gate. Queries see changes made earlier in the callback, including after an `await`.
An exception or cancellation before commit rolls back the batch. Other gated calls on the same
handle wait for the transaction to finish.

## Translating LINQ expressions

Use `LinqQueryPlan` from `SkyCD.Database.CouchbaseLite.Queries` when you have a
LINQ expression and want to execute it against a Couchbase Lite collection.

```csharp
var root = Array.Empty<MyRecord>().AsQueryable();
var queryable = root.Where(record => record.Score >= 10)
    .OrderByDescending(record => record.Score)
    .Take(5)
    .Select(record => record.Score);

var plan = LinqQueryPlan.Parse(queryable.Expression, typeof(MyRecord),
    rootExpression => ReferenceEquals(rootExpression.Value, root));
using var query = plan.CreateQuery(collection, $"{plan.Projection} AS score", ordered: true);
using var rows = query.Execute();
foreach (var row in rows)
    Console.WriteLine(row.GetInt("score"));
```

The plan supports scalar property filters, ordering, integer `Skip` and `Take`,
and scalar or identity projections. Unsupported expressions throw
`UnsupportedLinqQueryException` by default. Use `LinqQueryOptions` to map stored
field names and convert comparison values according to your document format.
Comparisons and paging values are bound as query parameters. The selection and
default ordering strings are caller-supplied SQL++ and should come from trusted code.

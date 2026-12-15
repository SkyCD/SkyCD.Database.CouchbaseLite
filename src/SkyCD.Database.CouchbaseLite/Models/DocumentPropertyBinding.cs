using System.Reflection;

namespace SkyCD.Database.CouchbaseLite.Models;

public sealed record DocumentPropertyBinding(string Name, PropertyInfo? Property);
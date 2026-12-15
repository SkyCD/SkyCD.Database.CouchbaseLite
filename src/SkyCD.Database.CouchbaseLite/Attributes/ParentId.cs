using System;

namespace SkyCD.Database.CouchbaseLite.Attributes;

[AttributeUsage(AttributeTargets.Property, Inherited = true, AllowMultiple = false)]
public sealed class ParentId : Attribute
{
}
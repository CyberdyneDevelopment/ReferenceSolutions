using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;

namespace FdwReferenceConfigurationSchema.Tools;

/// <summary>A physical, logical, or foreign key on a <see cref="SchemaContainer"/>.</summary>
public sealed class SchemaKey
{
    /// <summary>
    /// Gets or sets the key's id: <see cref="IdOf"/> of its schema, table and name. A foreign key holds the id of the key it references and no table name (FDW-9984).
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>Gets or sets the key name: <c>PK_{table}</c>, <c>LK_{table}_Id</c>, or <c>FK_{table}_{parent}</c>.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the kind of key: <c>Physical</c>, <c>Logical</c>, or <c>Foreign</c>.</summary>
    public string TypeId { get; set; } = string.Empty;

    /// <summary>Gets or sets the id of the parent's primary key (<c>PK_{parent}</c>) a foreign key points at; <see langword="null"/>, and omitted from the JSON, for any other kind.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Guid? ReferencedKeyId { get; set; }

    /// <summary>Gets or sets the columns the key is made of, in key order.</summary>
    public List<SchemaKeyField> KeyFields { get; set; } = [];

    /// <summary>
    /// The id of a key: the MD5 hash of the UTF-16 text <c>{schema}.{table}.{key name}</c>, read as a GUID. It is the value
    /// <c>CAST(HASHBYTES('MD5', N'{schema}.{table}.{key name}') AS UNIQUEIDENTIFIER)</c> gives in SQL Server, so the same text gives the
    /// same id here, in <c>dbo.DataStoreConfiguration</c> (FDW-10008) and in the schema files, and a foreign key cites its target without a lookup.
    /// </summary>
    /// <param name="schema">The schema (the path) the table is in.</param>
    /// <param name="table">The table (the container).</param>
    /// <param name="keyName">The key's name.</param>
    /// <returns>The key's id.</returns>
    public static Guid IdOf(string schema, string table, string keyName) =>
        new(MD5.HashData(Encoding.Unicode.GetBytes($"{schema}.{table}.{keyName}")));
}

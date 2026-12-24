using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;
using Fdw.Results;

namespace FdwReferenceData.FileSystem.WritePayloads;

/// <summary>The type the write payload shape collection is built on.</summary>
[ExcludeFromCodeCoverage]
public abstract class WritePayloadShapeBase : TypeOptionBase<WritePayloadShapeBase>, IWritePayloadShape
{
    /// <summary>Initializes the shape with its name and its place among the others.</summary>
    /// <param name="name">The shape's name.</param>
    /// <param name="order">Its place: a lower order is tried first.</param>
    protected WritePayloadShapeBase(string name, int order)
        : base(name)
    {
        Order = order;
    }

    /// <inheritdoc/>
    public int Order { get; }

    /// <inheritdoc/>
    public abstract bool Accepts(object input);

    /// <inheritdoc/>
    public abstract IGenericResult<IReadOnlyList<IReadOnlyDictionary<string, object?>>> Extract(object input, string containerName, FileSystemCommandTranslator translator);
}

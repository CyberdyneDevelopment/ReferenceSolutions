using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Results;

namespace FdwReferenceData.FileSystem.WritePayloads;

/// <summary>A single row, as a read-only name-to-value dictionary.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(WritePayloadShapes), "SingleRow")]
public sealed class SingleRowWritePayloadShape : WritePayloadShapeBase
{
    /// <summary>Initializes a new instance of the <see cref="SingleRowWritePayloadShape"/> class.</summary>
    public SingleRowWritePayloadShape()
        : base("SingleRow", 1)
    {
    }

    /// <inheritdoc/>
    public override bool Accepts(object input) => input is IReadOnlyDictionary<string, object?>;

    /// <inheritdoc/>
    public override IGenericResult<IReadOnlyList<IReadOnlyDictionary<string, object?>>> Extract(object input, string containerName, FileSystemCommandTranslator translator) =>
        GenericResult<IReadOnlyList<IReadOnlyDictionary<string, object?>>>.Success(new[] { (IReadOnlyDictionary<string, object?>)input });
}

using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Fdw.Collections.Attributes;
using Fdw.Results;

namespace FdwReferenceData.FileSystem.WritePayloads;

/// <summary>A sequence of rows, each a read-only dictionary.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(WritePayloadShapes), "RowSequence")]
public sealed class RowSequenceWritePayloadShape : WritePayloadShapeBase
{
    /// <summary>Initializes a new instance of the <see cref="RowSequenceWritePayloadShape"/> class.</summary>
    public RowSequenceWritePayloadShape()
        : base("RowSequence", 3)
    {
    }

    /// <inheritdoc/>
    public override bool Accepts(object input) => input is IEnumerable<IReadOnlyDictionary<string, object?>>;

    /// <inheritdoc/>
    public override IGenericResult<IReadOnlyList<IReadOnlyDictionary<string, object?>>> Extract(object input, string containerName, FileSystemCommandTranslator translator) =>
        GenericResult<IReadOnlyList<IReadOnlyDictionary<string, object?>>>.Success(((IEnumerable<IReadOnlyDictionary<string, object?>>)input).ToList());
}

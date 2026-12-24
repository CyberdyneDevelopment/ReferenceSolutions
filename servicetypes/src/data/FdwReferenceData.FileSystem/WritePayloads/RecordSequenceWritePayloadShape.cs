using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Fdw.Collections.Attributes;
using Fdw.Data.RowSources.Abstractions;
using Fdw.Results;

namespace FdwReferenceData.FileSystem.WritePayloads;

/// <summary>A sequence of data records, each read as its dictionary.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(WritePayloadShapes), "RecordSequence")]
public sealed class RecordSequenceWritePayloadShape : WritePayloadShapeBase
{
    /// <summary>Initializes a new instance of the <see cref="RecordSequenceWritePayloadShape"/> class.</summary>
    public RecordSequenceWritePayloadShape()
        : base("RecordSequence", 4)
    {
    }

    /// <inheritdoc/>
    public override bool Accepts(object input) => input is IEnumerable<DataRecord>;

    /// <inheritdoc/>
    public override IGenericResult<IReadOnlyList<IReadOnlyDictionary<string, object?>>> Extract(object input, string containerName, FileSystemCommandTranslator translator) =>
        GenericResult<IReadOnlyList<IReadOnlyDictionary<string, object?>>>.Success(((IEnumerable<DataRecord>)input).Select(record => record.ToDictionary()).ToList());
}

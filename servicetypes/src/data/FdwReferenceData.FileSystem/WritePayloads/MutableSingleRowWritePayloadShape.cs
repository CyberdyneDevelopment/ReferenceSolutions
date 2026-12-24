using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Results;

namespace FdwReferenceData.FileSystem.WritePayloads;

/// <summary>A single row, as a mutable dictionary: the shape a pipeline load sends.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(WritePayloadShapes), "MutableSingleRow")]
public sealed class MutableSingleRowWritePayloadShape : WritePayloadShapeBase
{
    /// <summary>Initializes a new instance of the <see cref="MutableSingleRowWritePayloadShape"/> class.</summary>
    public MutableSingleRowWritePayloadShape()
        : base("MutableSingleRow", 2)
    {
    }

    /// <inheritdoc/>
    public override bool Accepts(object input) => input is IDictionary<string, object?>;

    /// <inheritdoc/>
    public override IGenericResult<IReadOnlyList<IReadOnlyDictionary<string, object?>>> Extract(object input, string containerName, FileSystemCommandTranslator translator) =>
        GenericResult<IReadOnlyList<IReadOnlyDictionary<string, object?>>>.Success(new IReadOnlyDictionary<string, object?>[] { new ReadOnlyDictionary<string, object?>((IDictionary<string, object?>)input) });
}

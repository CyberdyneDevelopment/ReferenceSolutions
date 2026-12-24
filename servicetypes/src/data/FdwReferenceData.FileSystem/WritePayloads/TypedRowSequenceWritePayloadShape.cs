using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Fdw.Collections.Attributes;
using Fdw.Results;

namespace FdwReferenceData.FileSystem.WritePayloads;

/// <summary>A sequence of typed rows, each projected through the POCO mapper of its type; it is tried last because every sequence above is also a plain sequence.</summary>
[ExcludeFromCodeCoverage]
[TypeOption(typeof(WritePayloadShapes), "TypedRowSequence")]
public sealed class TypedRowSequenceWritePayloadShape : WritePayloadShapeBase
{
    /// <summary>Initializes a new instance of the <see cref="TypedRowSequenceWritePayloadShape"/> class.</summary>
    public TypedRowSequenceWritePayloadShape()
        : base("TypedRowSequence", 5)
    {
    }

    /// <inheritdoc/>
    public override bool Accepts(object input) => input is IEnumerable;

    /// <inheritdoc/>
    public override IGenericResult<IReadOnlyList<IReadOnlyDictionary<string, object?>>> Extract(object input, string containerName, FileSystemCommandTranslator translator) =>
        translator.ProjectTypedRows((IEnumerable)input, containerName);
}

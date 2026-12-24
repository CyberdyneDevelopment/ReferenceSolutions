using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Fdw.Collections;
using Fdw.Collections.Attributes;
using Fdw.Results;

namespace FdwReferenceData.FileSystem.WritePayloads;

/// <summary>
/// The shapes the payload of a write to a file container may have, tried in the order each states (<see cref="IWritePayloadShape.Order"/>): the
/// first that accepts a payload reads it. A payload no shape accepts gets <c>NotFound</c> and is refused as an unsupported write payload.
/// </summary>
[ExcludeFromCodeCoverage]
[TypeCollection(typeof(WritePayloadShapeBase), typeof(IWritePayloadShape), typeof(WritePayloadShapes))]
public abstract partial class WritePayloadShapes : TypeCollectionBase<WritePayloadShapeBase, IWritePayloadShape>
{
    /// <summary>Finds the shape that reads a payload: the first by order that accepts it.</summary>
    /// <param name="input">The payload.</param>
    /// <returns>The shape, or <c>NotFound</c> when none accepts it.</returns>
    public static IWritePayloadShape Of(object input)
    {
        foreach (var shape in All().Where(candidate => !ReferenceEquals(candidate, NotFound)).OrderBy(candidate => candidate.Order))
        {
            if (shape.Accepts(input))
                return shape;
        }

        return NotFound;
    }
}

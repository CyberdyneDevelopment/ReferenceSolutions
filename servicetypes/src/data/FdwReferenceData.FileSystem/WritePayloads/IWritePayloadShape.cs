using System.Collections.Generic;
using Fdw.Collections;
using Fdw.Results;

namespace FdwReferenceData.FileSystem.WritePayloads;

/// <summary>One shape the payload of a write to a file container may have, and how its rows are read from it.</summary>
public interface IWritePayloadShape : ITypeOption<int, IWritePayloadShape>
{
    /// <summary>Gets the place of this shape among the others: the shape with the lowest order that accepts a payload reads it.</summary>
    int Order { get; }

    /// <summary>Says whether a payload has this shape.</summary>
    /// <param name="input">The payload.</param>
    /// <returns><c>true</c> when this shape reads it.</returns>
    bool Accepts(object input);

    /// <summary>Reads the rows from a payload this shape accepts.</summary>
    /// <param name="input">The payload.</param>
    /// <param name="containerName">The container written, for a refusal.</param>
    /// <param name="translator">The translator, for the shape that projects typed rows.</param>
    /// <returns>The rows, or the refusal.</returns>
    IGenericResult<IReadOnlyList<IReadOnlyDictionary<string, object?>>> Extract(object input, string containerName, FileSystemCommandTranslator translator);
}

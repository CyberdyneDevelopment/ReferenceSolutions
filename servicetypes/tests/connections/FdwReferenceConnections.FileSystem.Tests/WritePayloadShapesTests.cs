using FdwReferenceData.FileSystem.WritePayloads;
using Shouldly;
using Xunit;

namespace FdwReferenceConnections.FileSystem.Tests;

/// <summary>
/// The payload of a write to a file container is read by the first shape, by its order, that accepts it (FDW-4403). A list of read-only
/// dictionaries is also a plain sequence, so the shape for rows must be tried before the shape for typed rows.
/// </summary>
public sealed class WritePayloadShapesTests
{
    private sealed class TypedRow
    {
        public int Id { get; init; }
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Data")]
    public void ADictionaryIsASingleRow()
    {
        WritePayloadShapes.Of(new Dictionary<string, object?> { ["Id"] = 1 }).Name.ShouldBe("SingleRow");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Data")]
    public void AListOfReadOnlyDictionariesIsARowSequenceNotTypedRows()
    {
        var rows = new List<IReadOnlyDictionary<string, object?>> { new Dictionary<string, object?> { ["Id"] = 1 } };

        WritePayloadShapes.Of(rows).Name.ShouldBe("RowSequence");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Data")]
    public void APlainSequenceOfTypedRowsIsTypedRows()
    {
        WritePayloadShapes.Of(new object[] { new TypedRow { Id = 1 } }).Name.ShouldBe("TypedRowSequence");
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Data")]
    public void APayloadThatIsNoRowAndNoSequenceMatchesNoShape()
    {
        ReferenceEquals(WritePayloadShapes.Of(5), WritePayloadShapes.NotFound).ShouldBeTrue();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "Data")]
    public void TheShapesAreTriedInTheirDeclaredOrder()
    {
        WritePayloadShapes.All()
            .Where(shape => !ReferenceEquals(shape, WritePayloadShapes.NotFound))
            .OrderBy(shape => shape.Order)
            .Select(shape => shape.Name)
            .ShouldBe(["SingleRow", "MutableSingleRow", "RowSequence", "RecordSequence", "TypedRowSequence"]);
    }
}

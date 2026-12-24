using System.Reflection;
using FdwReferenceConnections.MsSql.Mapping;

namespace FdwReferenceConnections.MsSql.Tests.Mapping;

/// <summary>
/// Tests for the MsSqlConnection mapping API structure and contracts.
/// These tests verify the API surface without requiring an actual SqlDataReader.
/// </summary>
/// <remarks>
/// The behavior over a real SqlDataReader (ordinals, converters, nulls) is proved by <c>RealMsSql/RealMsSqlRowMappingTests</c> (FDW-9149).
/// </remarks>
public sealed class MsSqlConnectionMappingApiTests
{
    #region API Surface Tests

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void CreateMappingContextMethodExists()
    {
        // Arrange
        var type = typeof(MsSqlConnection);

        // Act
        var method = type.GetMethod("CreateMappingContext", BindingFlags.Static | BindingFlags.NonPublic);

        // Assert
        method.ShouldNotBeNull();
        method.ReturnType.ShouldBe(typeof(RowMappingContext));
        method.GetParameters().Length.ShouldBe(2);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void MapReaderRowToDictionaryWithContextMethodExists()
    {
        // Arrange
        var type = typeof(MsSqlConnection);

        // Act - Get the context-based overload (legacy overload was removed)
        var methods = type.GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
            .Where(m => m.Name == "MapReaderRowToDictionary")
            .ToList();

        // Assert - Should have 1 overload: (reader, context)
        methods.Count.ShouldBe(1);

        var contextOverload = methods.FirstOrDefault(m =>
            m.GetParameters().Any(p => p.ParameterType == typeof(RowMappingContext)));
        contextOverload.ShouldNotBeNull();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void ReturnDictionaryMethodExists()
    {
        // Arrange
        var type = typeof(MsSqlConnection);

        // Act
        var method = type.GetMethod("ReturnDictionary", BindingFlags.Static | BindingFlags.NonPublic);

        // Assert
        method.ShouldNotBeNull();
        method.ReturnType.ShouldBe(typeof(void));
        method.GetParameters().Length.ShouldBe(1);
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void LegacyOverloadWasRemoved()
    {
        // Arrange
        var type = typeof(MsSqlConnection);

        // Act - Verify the legacy overload (reader, container) no longer exists
        var methods = type.GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
            .Where(m => m.Name == "MapReaderRowToDictionary")
            .ToList();

        var legacyOverload = methods.FirstOrDefault(m =>
            m.GetParameters().All(p => p.ParameterType != typeof(RowMappingContext)));

        // Assert - Legacy overload was replaced by context-based overload
        legacyOverload.ShouldBeNull();
    }

    #endregion

    #region RowMappingContext Structure Tests

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void RowMappingContextHasExpectedFields()
    {
        // Arrange
        var type = typeof(RowMappingContext);

        // Assert - Verify public readonly fields exist
        var fieldOrdinals = type.GetField("FieldOrdinals");
        fieldOrdinals.ShouldNotBeNull();

        var converters = type.GetField("Converters");
        converters.ShouldNotBeNull();

        var fieldNames = type.GetField("FieldNames");
        fieldNames.ShouldNotBeNull();

        var fieldCount = type.GetField("FieldCount");
        fieldCount.ShouldNotBeNull();
    }

    [Fact]
    [Trait("Priority", "P1")]
    [Trait("Category", "DataIntegrity")]
    public void RowMappingContextCreateMethodExists()
    {
        // Arrange
        var type = typeof(RowMappingContext);

        // Act
        var method = type.GetMethod("Create", BindingFlags.Static | BindingFlags.Public);

        // Assert
        method.ShouldNotBeNull();
        method.ReturnType.ShouldBe(typeof(RowMappingContext));
    }

    #endregion
}

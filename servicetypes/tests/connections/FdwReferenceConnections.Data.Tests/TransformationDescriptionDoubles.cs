using System;
using System.Collections.Generic;
using System.Threading;
using Fdw.Results;
using Fdw.Services.Configuration;
using Fdw.Services.Descriptions;
using Moq;

namespace Fdw.Services.Data.Tests;

/// <summary>
/// A strict descriptions writer and description queries that state their answers (success, no text held) and throw on any other call, for the data set tests that
/// build the transformation provider only because a data set resolves field mappings through it: the provider describes each transformation on a save and its text
/// is read with it (FDW-6208, FDW-8146), and <c>TransformationDescriptionsTests</c> covers what it asks.
/// </summary>
internal static class TransformationDescriptionDoubles
{
    /// <summary>A writer whose every call succeeds.</summary>
    public static IDescriptionWriter Writer()
    {
        var writer = new Mock<IDescriptionWriter>(MockBehavior.Strict);
        writer
            .Setup(w => w.Describe("Transformation", "Text", It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<ConfigurationWriteScope>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult.Success());
        writer
            .Setup(w => w.DeleteAbout("Transformation", It.IsAny<Guid>(), It.IsAny<ConfigurationWriteScope>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult.Success());
        return writer.Object;
    }

    /// <summary>Description queries that hold no description: a read of transformations by key finds no text and leaves each as it is.</summary>
    public static IDescriptionQueries Queries()
    {
        var queries = new Mock<IDescriptionQueries>(MockBehavior.Strict);
        queries
            .Setup(q => q.OwnTexts("Transformation", It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(GenericResult<IReadOnlyDictionary<Guid, string>>.Success(new Dictionary<Guid, string>()));
        return queries.Object;
    }
}

using System.Collections.Generic;
using Fdw.Data.Abstractions;
using Fdw.Data.Http.Containers;
using Fdw.Data.Http.Paths;
using Fdw.Results;
using Fdw.Services.Connections;
using Fdw.Services.Data.Builders;
using Fdw.Services.Data.DataNodes;
using Fdw.Services.Data.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.Http;

/// <summary>
/// The Http data store's builder. It builds the same containers as the generic builder, except that each container's address is an <see cref="HttpPath"/>, which a
/// run can replace: a source reads the declared container at another request path, query string included, so the symbols, sites and dates of a request come from
/// the run's parameters.
/// </summary>
public sealed class HttpDataStoreBuilder : DataStoreBuilderBase
{
    private readonly IFormatType _defaultResponseFormat;

    /// <summary>Initializes a new instance of the <see cref="HttpDataStoreBuilder"/> class.</summary>
    /// <param name="defaultResponseFormat">The format a container is read as when its own configuration declares none.</param>
    /// <param name="logger">Logger for build diagnostics.</param>
    public HttpDataStoreBuilder(IFormatType defaultResponseFormat, ILogger? logger = null)
        : base(logger)
    {
        _defaultResponseFormat = defaultResponseFormat;
    }

    /// <summary>
    /// Refuses a store whose configuration names a container type that ContainerTypes does not hold (FDW-6387): the lookup answers the
    /// NotFound placeholder then, and a container is never built with it as its type.
    /// </summary>
    /// <param name="config">The store configuration.</param>
    /// <returns>Success, or a failure naming the first container whose type is not registered.</returns>
    protected override IGenericResult ValidateConfiguration(IDataStoreImplementationConfiguration config)
    {
        foreach (var path in config.Paths)
        {
            foreach (var container in path.Containers)
            {
                // The one rule the store's save asks (FDW-6428, FDW-6387): a container states a registered type, and the Http data store type holds it (Endpoint only).
                var held = DataContainerTypeRule.Check(container, new HttpDataStoreType(), Logger);
                if (held.IsFailure)
                    return held;
            }
        }

        return GenericResult.Success();
    }

    // ValidateConfiguration has refused a container with no TypeId, so the type is the one the configuration states.
    private static IContainerType ContainerTypeOf(DataContainerConfiguration containerCfg)
        => ContainerTypes.ByName(containerCfg.TypeId!);

    /// <inheritdoc/>
    protected override IDataContainer BuildContainer(
        DataContainerConfiguration containerCfg,
        IDataNodePath parent,
        IReadOnlyList<IDataField> fields,
        IReadOnlyList<IContainerKey> keys,
        IGenericResult<IReadOnlyList<ReferencingKeyBinding>> referencingKeys)
    {
        var containerType = ContainerTypeOf(containerCfg);

        DataStoreLoaderLog.ContainerSubtypeChosen(Logger, containerCfg.Name, containerType.Name);
        DataStoreLoaderLog.ContainerFieldsBuilt(Logger, containerCfg.Name, fields.Count);

        var format = ContainerComposition.ResolveFormat(containerCfg, _defaultResponseFormat);

        return new DataContainer(
            containerCfg.Name,
            containerCfg.Description,
            parent,
            fields,
            keys,
            referencingKeys,
            containerType,
            format,
            new HttpPath(parent.Name),
            [.. containerType.SupportedOperations],
            ContainerComposition.BuildMetadata(containerCfg, format),
            Logger);
    }
}

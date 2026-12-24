using System;
using Fdw.Web.RestEndpoints.EndpointTypeOptions;

namespace FdwReferenceDocumentRecords.Endpoints.DocumentRecordEndpointOptions;

/// <summary>Base for the options that declare this app's document record endpoints.</summary>
public abstract class DocumentRecordEndpointBase : EndpointTypeOptionBase
{
    /// <inheritdoc />
    protected DocumentRecordEndpointBase(string name, Type endpointType, string description)
        : base(name, endpointType, description, "DocumentRecordEndpoint")
    {
    }
}

/// <summary>Base for the options that declare this app's document record endpoints.</summary>
/// <typeparam name="TEndpoint">The endpoint class this option declares.</typeparam>
public abstract class DocumentRecordEndpointBase<TEndpoint> : DocumentRecordEndpointBase
    where TEndpoint : class
{
    /// <inheritdoc />
    protected DocumentRecordEndpointBase()
        : base(DeriveName(typeof(TEndpoint)), typeof(TEndpoint), $"The {DeriveName(typeof(TEndpoint))} endpoint.")
    {
    }
}

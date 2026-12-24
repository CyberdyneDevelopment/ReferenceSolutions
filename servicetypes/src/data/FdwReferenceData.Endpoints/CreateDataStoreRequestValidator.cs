using System.Diagnostics.CodeAnalysis;
using FastEndpoints;
using FluentValidation;
using Fdw.Services.Data.Endpoints;
using Fdw.Services.Data.Abstractions;

namespace FdwReferenceDataStores.Endpoints;

/// <summary>
/// Validator for POST /datastores. Why: the framework Create endpoint base doesn't ship a
/// validator and FastEndpoints only scans the entry assembly, so the request flows to the
/// handler with empty fields and crashes with FDW-5364. Catching missing Name/ConnectionName
/// here turns those into structured 400 responses.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class CreateDataStoreRequestValidator : Validator<CreateDataStoreRequest>
{
    /// <inheritdoc />
    public CreateDataStoreRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Name is required")
            .MinimumLength(3).WithMessage("Name must be at least 3 characters")
            .MaximumLength(128).WithMessage("Name must not exceed 128 characters");

        // An abstract data store (FDW-8723) is created with no connection: the route refuses one stated with it, by name. Every other store needs one.
        When(x => !(x.StoreType is { } storeType && DataStoreTypes.ByName(storeType).IsAbstract), () =>
        {
            RuleFor(x => x.ConnectionName)
                .NotEmpty().WithMessage("ConnectionName is required");
        });

        RuleFor(x => x.ConnectionName)
            .MaximumLength(128).WithMessage("ConnectionName must not exceed 128 characters");
    }
}

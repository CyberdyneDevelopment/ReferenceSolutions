using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Calculations.Endpoints.CalculationEntities;
using Fdw.Results;
using Fdw.Services.Calculations.Abstractions;
using Fdw.Services.Configuration;
using Microsoft.Extensions.Logging;

namespace FdwReferenceCalculations.Endpoints;

/// <summary>
/// Creates a new calculation entity.
/// </summary>
[ExcludeFromCodeCoverage]
public class CreateCalculationEntityEndpoint : CreateCalculationEntityEndpointBase
{
    private readonly ICalculationEntityService _service;

    /// <summary>
    /// Initializes a new instance of <see cref="CreateCalculationEntityEndpoint"/>.
    /// </summary>
    public CreateCalculationEntityEndpoint(ILogger<CreateCalculationEntityEndpoint> logger, ICalculationEntityService service) : base(logger)
    {
        _service = service;
    }

    /// <inheritdoc/>
    protected override async Task<IGenericResult<bool>> CheckExists(
        CreateCalculationEntityRequest request, CancellationToken ct)
    {
        var result = await _service.GetCalculation(request.Name, ct).ConfigureAwait(false);

        // Missing is the answer this asks for; any other failure (a cancel, a store that is down) is passed up with its own code, so a create does not go ahead on it (FDW-7144).
        return result.IsFailure && !FailureCategory.IsMissing(result) ? result.ToNewResult<bool>() : GenericResult<bool>.Success(result.IsSuccess);
    }

    /// <inheritdoc/>
    protected override async Task<IGenericResult<CalculationEntityDetailDto>> Create(
        CreateCalculationEntityRequest request, CancellationToken ct)
    {
        var inputs = CalculationEntityInputMapper.ToInputs(request.Inputs, Logger);
        if (!inputs.IsSuccess || inputs.Value is not { } mappedInputs)
        {
            return inputs.ToNewResult<CalculationEntityDetailDto>();
        }

        var output = new CalculationOutputSpec
        {
            OutputDataSetName = request.OutputDataSetName ?? string.Empty,
            ResultFieldName = request.ResultFieldName ?? string.Empty,
            ResultDataTypeName = request.ResultDataTypeName
        };

        // The implementation is the record a calculation is written as, so the type's own settings
        // are required here; the validator has already refused a request without them.
        var typed = CalculationTypedConfigurationReader.Read(
            request.CalculationEntityType, request.Configuration!.Value, Logger);
        if (typed.IsFailure)
        {
            return typed.ToNewResult<CalculationEntityDetailDto>();
        }

        // A workspace the request states owns the calculation instead of the default one, in the unit that makes it (FDW-9475).
        using var stated = StatedPlacement.State(request.OwningWorkspace, "Calculation");
        var result = await _service.CreateCalculation(
            request.Name,
            request.Description,
            request.CalculationEntityType,
            mappedInputs,
            output,
            request.IsEnabled ?? throw new InvalidOperationException("A create-calculation request reached the endpoint without IsEnabled; its validator refuses that."),
            typed.Value!,
            ct).ConfigureAwait(false);

        if (result.IsFailure)
        {
            return result.ToNewResult<CalculationEntityDetailDto>();
        }

        return GenericResult<CalculationEntityDetailDto>.Success(
            CalculationEntityDetailMapper.ToDetail(result.Value!));
    }
}

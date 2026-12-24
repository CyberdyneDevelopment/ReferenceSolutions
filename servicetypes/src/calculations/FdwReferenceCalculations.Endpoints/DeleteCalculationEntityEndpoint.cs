using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Calculations.Endpoints.CalculationEntities;
using Fdw.Results;
using Fdw.Services.Calculations.Abstractions;
using Microsoft.Extensions.Logging;

namespace FdwReferenceCalculations.Endpoints;

/// <summary>
/// Soft-deletes a calculation entity.
/// </summary>
[ExcludeFromCodeCoverage]
public class DeleteCalculationEntityEndpoint : DeleteCalculationEntityEndpointBase
{
    private readonly ICalculationEntityService _service;

    /// <summary>
    /// Initializes a new instance of <see cref="DeleteCalculationEntityEndpoint"/>.
    /// </summary>
    public DeleteCalculationEntityEndpoint(ILogger<DeleteCalculationEntityEndpoint> logger, ICalculationEntityService service) : base(logger)
    {
        _service = service;
    }

    /// <inheritdoc/>
    protected override async Task<IGenericResult<bool>> CheckExistsForDelete(
        CalculationEntityIdRequest request, CancellationToken ct)
    {
        var result = await _service.GetCalculationById(request.Id, ct).ConfigureAwait(false);

        // Missing is the answer this asks for; any other failure (a cancel, a store that is down) is passed up with its own code, never answered as not found (FDW-7144).
        return result.IsFailure && !FailureCategory.IsMissing(result) ? result.ToNewResult<bool>() : GenericResult<bool>.Success(result.IsSuccess);
    }

    /// <inheritdoc/>
    protected override async Task<IGenericResult> Delete(
        CalculationEntityIdRequest request, CancellationToken ct)
    {
        return await _service.DeleteCalculation(request.Id, ct).ConfigureAwait(false);
    }
}

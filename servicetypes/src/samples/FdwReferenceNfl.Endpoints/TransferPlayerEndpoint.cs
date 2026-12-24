using System.Diagnostics.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FastEndpoints;
using Fdw.Commands.Data;
using Fdw.Commands.Data.Extensions;
using Fdw.Services.Data;
using Fdw.Services.Data.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using FdwReferenceNfl.Endpoints.Logging;
using Fdw.Web.RestEndpoints.ErrorMapping;
using Fdw.Results;

namespace FdwReferenceNfl.Endpoints;

/// <summary>
/// Transfers a player to a new team.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class TransferPlayerEndpoint : Endpoint<TransferPlayerRequest, PlayerRecord>
{
    private readonly IDataGatewayProvider _dataGateways;
    private readonly DataSetConfigurationProvider _dataSetProvider;
    private readonly ILogger<TransferPlayerEndpoint> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="TransferPlayerEndpoint"/> class.
    /// </summary>
    public TransferPlayerEndpoint(IDataGatewayProvider dataGateways, DataSetConfigurationProvider dataSetProvider, ILogger<TransferPlayerEndpoint> logger)
    {
        _dataGateways = dataGateways;
        _dataSetProvider = dataSetProvider;
        _logger = logger ?? NullLogger<TransferPlayerEndpoint>.Instance;
    }

    /// <inheritdoc/>
    public override void Configure()
    {
        Post("/nfl/players/{PlayerId}/transfer");
        Policies("datasets:write");
        Summary(s => s.Summary = "Transfer a player to a new team");
    }

    /// <inheritdoc/>
    public override async Task HandleAsync(TransferPlayerRequest req, CancellationToken ct)
    {
        NflLog.TransferringPlayer(_logger, req.PlayerId, req.TeamId);

        var dsResult = await _dataSetProvider.Get("NflPlayers", ct);
        if (!dsResult.IsSuccess)
        {
            NflLog.TransferPlayerFailed(_logger, req.PlayerId, "Failed to resolve NflPlayers DataSet");
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(dsResult, HttpContext)).ConfigureAwait(false);
            return;
        }

        var src = dsResult.Value?.Sources.Where(s => s.IsCurrent && !s.IsDeleted).OrderBy(s => s.Priority).FirstOrDefault();
        if (src is null)
        {
            NflLog.TransferPlayerFailed(_logger, req.PlayerId, "No active source found for NflPlayers DataSet");
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(GenericResult.Failure(NflLog.TransferPlayerReturnedNothing(_logger)), HttpContext)).ConfigureAwait(false);
            return;
        }

        // Query existing player
        var getCommand = DataQuery.From<PlayerRecord>(src.DataStoreName, src.PathValue, src.ContainerName)
            .Where("Id", req.PlayerId)
            .Build();

        var getResult = await _dataGateways.ByName("Main").Execute<IEnumerable<PlayerRecord>>(getCommand, ct);

        if (!getResult.IsSuccess)
        {
            NflLog.TransferPlayerFailed(_logger, req.PlayerId, getResult.CurrentMessage!);
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(getResult, HttpContext)).ConfigureAwait(false);
            return;
        }

        var player = getResult.Value!.FirstOrDefault();
        if (player == null)
        {
            NflLog.TransferPlayerNotFound(_logger, req.PlayerId);
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(GenericResult.Failure(NflLog.TransferPlayerNotFound2(_logger)), HttpContext)).ConfigureAwait(false);
            return;
        }

        var now = DateTimeOffset.UtcNow;

        // Build updated record with new team
        var updated = new PlayerRecord
        {
            Id = player.Id,
            TeamId = req.TeamId,
            FirstName = player.FirstName,
            LastName = player.LastName,
            Position = player.Position,
            JerseyNumber = player.JerseyNumber,
            HeightInches = player.HeightInches,
            WeightLbs = player.WeightLbs,
            College = player.College,
            DraftYear = player.DraftYear,
            DraftRound = player.DraftRound,
            DraftPick = player.DraftPick,
            IsActive = player.IsActive,
            CreateDate = player.CreateDate,
            CreateBy = player.CreateBy,
            CreateOnBehalfOf = player.CreateOnBehalfOf,
            ModifyDate = now,
            ModifyBy = "api",
            ModifyOnBehalfOf = string.Empty
        };

        var updateCommand = new UpdateCommandBuilder<PlayerRecord>(src.ContainerName)
            .DataStore(src.DataStoreName)
            .Path(src.PathValue)
            .Where("Id", req.PlayerId)
            // Only what a transfer changes (FDW-8698): the player was read with the fields a plain read returns, so writing the record back whole
            // would set any withheld field to its default.
            .Sets(nameof(PlayerRecord.TeamId), nameof(PlayerRecord.ModifyDate), nameof(PlayerRecord.ModifyBy), nameof(PlayerRecord.ModifyOnBehalfOf))
            .Value(updated);

        var updateResult = await _dataGateways.ByName("Main").Execute<int>(updateCommand, ct);

        if (!updateResult.IsSuccess)
        {
            NflLog.TransferPlayerFailed(_logger, req.PlayerId, updateResult.CurrentMessage!);
            await Send.ResultAsync(ResultHttpStatusMapper.Answer(updateResult, HttpContext)).ConfigureAwait(false);
            return;
        }

        NflLog.PlayerTransferred(_logger, req.PlayerId, req.TeamId);
        await Send.OkAsync(updated, ct);
    }
}

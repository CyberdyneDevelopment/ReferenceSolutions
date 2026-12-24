using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Collections.Attributes;
using Fdw.Commands.Data.Extensions;
using Fdw.Results;
using Fdw.Services.SecretManagers.Abstractions.Handlers;
using Fdw.Services.SecretManagers.Abstractions.Results;
using Fdw.Services.SecretManagers.Commands;
using Fdw.Services.SecretManagers.Handlers;
using FdwReferenceSecretManagers.MsSql.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceSecretManagers.MsSql.Handlers;

/// <summary>
/// Handler for DeleteSecret commands against SQL Server.
/// Performs soft delete using IsDeleted/IsCurrent flags.
/// </summary>
[TypeOption(typeof(MsSqlCommandHandlers), "DeleteSecret")]
[ExcludeFromCodeCoverage(Justification = "TypeOption handler - integration tested")]
public sealed class MsSqlDeleteSecretHandler
    : SecretManagerCommandHandlerBase<DeleteSecretManagerCommand, IGenericResult>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MsSqlDeleteSecretHandler"/> class.
    /// </summary>
    public MsSqlDeleteSecretHandler()
        : base(name: "DeleteSecret")
    {
    }

    /// <inheritdoc />
    protected override async Task<IGenericResult<IGenericResult>> Execute(
        DeleteSecretManagerCommand command,
        ISecretManagerExecutionContext context,
        CancellationToken cancellationToken)
    {
        if (context is not MsSqlExecutionContext sqlContext)
        {
            return GenericResult<IGenericResult>.Failure(
                SecretManagerResultCodes.ByName("InvalidExecutionContext"),
                context.Logger,
                ResultDetails.Create().With("ExpectedType", nameof(MsSqlExecutionContext)));
        }

        if (string.IsNullOrWhiteSpace(command.SecretKey))
        {
            return GenericResult<IGenericResult>.Failure(
                MsSqlSecretManagerLogger.SecretKeyRequired(sqlContext.Logger, "DeleteSecret"));
        }

        var config = sqlContext.MsSqlConfiguration;
        MsSqlSecretManagerLogger.TraceSqlQueryExecution(sqlContext.Logger, "DeleteSecret", config.Schema, config.TableName);

        // Soft delete: mark as IsDeleted=1, IsCurrent=0
        var deleteRow = new SecretRow
        {
            SecretKey = command.SecretKey, SecretValue = string.Empty, Version = 0,
            SecretType = string.Empty, Description = null, ExpiresAt = null,
            CreateDate = DateTimeOffset.UtcNow, ModifyDate = DateTimeOffset.UtcNow,
            IsCurrent = false, IsDeleted = true
        };

        var update = new UpdateCommandBuilder<SecretRow>(config.TableName)
            .DataStore(sqlContext.DataStoreName)
            .Path(config.Schema)
            .Where("SecretKey", command.SecretKey)
            .Where("IsCurrent", true)
            .Where("IsDeleted", false)
            // Only the flags and the change time (FDW-8698): the row below states no value, version, type or creation time, and writing it whole
            // blanked the deleted version's secret, version and history.
            .Sets(nameof(SecretRow.IsCurrent), nameof(SecretRow.IsDeleted), nameof(SecretRow.ModifyDate))
            .CommandTimeout(sqlContext.CommandTimeout, sqlContext.CommandTimeoutOwner)
            .Value(deleteRow);

        var result = await sqlContext.Gateway
            .Execute(update.Command, sqlContext.SecretTarget, cancellationToken)
            .ConfigureAwait(false);

        if (result.IsFailure)
        {
            return result.ToNewResult<IGenericResult>();
        }

        MsSqlSecretManagerLogger.SecretDeleted(sqlContext.Logger, command.SecretKey, config.Schema, config.TableName);
        return GenericResult<IGenericResult>.Success(GenericResult.Success());
    }

    /// <inheritdoc />
    protected override IGenericResult ValidateTypedCommand(DeleteSecretManagerCommand command, ILogger logger)
    {
        if (string.IsNullOrWhiteSpace(command.SecretKey))
        {
            return GenericResult.Failure(
                SecretManagerResultCodes.ByName("SecretKeyRequired"),
                logger,
                ResultDetails.Create().With("Operation", "DeleteSecret"));
        }

        return GenericResult.Success();
    }
}

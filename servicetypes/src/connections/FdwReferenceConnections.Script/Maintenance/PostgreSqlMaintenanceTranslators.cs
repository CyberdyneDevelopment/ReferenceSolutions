using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;
using Fdw.Collections.Attributes;
using Fdw.Services.Connections.Abstractions;

namespace FdwReferenceConnections.Script;

/// <summary>The maintenance commands PostgreSQL carries out, one translator for each (FDW-10372).</summary>
[ExcludeFromCodeCoverage]
[TypeCollection(typeof(MaintenanceTranslatorBase), typeof(IMaintenanceTranslator), typeof(PostgreSqlMaintenanceTranslators))]
public abstract partial class PostgreSqlMaintenanceTranslators : TypeCollectionBase<MaintenanceTranslatorBase, IMaintenanceTranslator>
{
}

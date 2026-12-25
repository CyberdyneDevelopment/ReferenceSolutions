using System.Diagnostics.CodeAnalysis;
using Fdw.Collections;
using Fdw.Collections.Attributes;
using Fdw.Services.Connections.Abstractions;

namespace FdwReferenceConnections.Script;

/// <summary>The maintenance commands SQL Server carries out, one translator for each (FDW-10372).</summary>
[ExcludeFromCodeCoverage]
[TypeCollection(typeof(MaintenanceTranslatorBase), typeof(IMaintenanceTranslator), typeof(MsSqlMaintenanceTranslators))]
public abstract partial class MsSqlMaintenanceTranslators : TypeCollectionBase<MaintenanceTranslatorBase, IMaintenanceTranslator>
{
}

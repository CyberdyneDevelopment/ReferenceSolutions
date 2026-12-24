using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Fdw.Data.Abstractions;
using Fdw.Data.RowSources.Abstractions;
using Fdw.Results;
using FdwReferenceConnections.FileSystem.Abstractions.Logging;
using Microsoft.Extensions.Logging;

namespace FdwReferenceConnections.FileSystem;

/// <summary>
/// A file's rows handed out as its format parses them from the file stream (FDW-4967): memory holds the record being read and the format
/// reader's buffer, never the whole file.
/// </summary>
/// <remarks>
/// <para>
/// The first record is read when the source opens, and its fields, then the container's declared fields it lacks, are the schema: every
/// field the file carries, declared or not, so the fields of one file can be compared with another's (FDW-3089). A later row that carries
/// a field outside the schema stops the read with <c>StreamedFileFieldsChanged</c>, naming it; a field a row leaves out is null. A format
/// whose records differ in their fields (JSON) may add declared fields later, never undeclared ones (FDW-4971).
/// </para>
/// <para>
/// It is a forward read of one open file: it can be enumerated once, and a second enumeration fails with <c>StreamAlreadyRead</c>. It owns
/// the file stream and the format reader and disposes both.
/// </para>
/// </remarks>
internal sealed class StreamedFileRecordSource : IRecordSource<DataRecord>
{
    private readonly IRecordSource<DataRecord> _source;
    private readonly Stream _stream;
    private readonly IAsyncEnumerator<IGenericResult<DataRecord>> _records;
    private readonly string _container;
    private readonly string _connectionName;
    private readonly ILogger _logger;
    private readonly IReadOnlyList<IDataField> _declared;
    private HashSet<string> _names = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, object?>? _first;
    private bool _started;

    private StreamedFileRecordSource(
        IRecordSource<DataRecord> source,
        Stream stream,
        IAsyncEnumerator<IGenericResult<DataRecord>> records,
        IReadOnlyList<IDataField> declared,
        string container,
        string connectionName,
        ILogger logger)
    {
        _source = source;
        _stream = stream;
        _records = records;
        _container = container;
        _connectionName = connectionName;
        _logger = logger;
        _declared = declared;
        Schema = RowListRecordSource.SchemaOfRows([]);
    }

    /// <inheritdoc />
    public RecordSchema Schema { get; private set; }

    /// <summary>Opens the file's rows: reads the first record, whose fields become the schema.</summary>
    /// <param name="source">The format's reader over the file stream; owned from here on.</param>
    /// <param name="stream">The file stream; owned from here on.</param>
    /// <param name="declared">The container's declared fields; those the first record lacks follow its own in the schema.</param>
    /// <param name="container">The container read, for the messages.</param>
    /// <param name="connectionName">The connection, for the messages.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="cancellationToken">The cancellation token for the whole read.</param>
    /// <returns>The source, or why the first record could not be read (the stream and reader are released then).</returns>
    public static async Task<IGenericResult<IRecordSource<DataRecord>>> Open(
        IRecordSource<DataRecord> source,
        Stream stream,
        IReadOnlyList<IDataField> declared,
        string container,
        string connectionName,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        var file = new StreamedFileRecordSource(
            source, stream, source.Read(cancellationToken).GetAsyncEnumerator(cancellationToken), declared, container, connectionName, logger);
        var first = await file.ReadFirst().ConfigureAwait(false);
        if (first.IsFailure)
        {
            await file.DisposeAsync().ConfigureAwait(false);
            return first.ToNewResult<IRecordSource<DataRecord>>();
        }

        return GenericResult<IRecordSource<DataRecord>>.Success(file);
    }

    /// <inheritdoc />
    public IEnumerable<IGenericResult<DataRecord>> Read() => Read(CancellationToken.None).ToBlockingEnumerable();

    /// <inheritdoc />
    public async IAsyncEnumerable<IGenericResult<DataRecord>> Read([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (_started)
        {
            yield return GenericResult<DataRecord>.Failure(FileSystemConnectionLog.StreamAlreadyRead(_logger, _connectionName, _container));
            yield break;
        }

        _started = true;
        if (_first is null)
            yield break;

        yield return GenericResult<DataRecord>.Success(RowListRecordSource.Record(Schema, _first));
        _first = null;

        var row = 1L;
        while (await _records.MoveNextAsync().ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            row++;
            var next = Next(_records.Current, row);
            yield return next;
            if (next.IsFailure)
                yield break;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _source.Dispose();
        _stream.Dispose();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _records.DisposeAsync().ConfigureAwait(false);
        await _source.DisposeAsync().ConfigureAwait(false);
        await _stream.DisposeAsync().ConfigureAwait(false);
    }

    // The first record fixes the schema: the fields it carries, in its order. An empty file has no fields and no rows.
    private async Task<IGenericResult> ReadFirst()
    {
        if (!await _records.MoveNextAsync().ConfigureAwait(false))
            return GenericResult.Success();

        var first = _records.Current;
        if (first.IsFailure)
            return first;

        _first = Row(first.Value);
        var names = new List<string>(_first.Keys);
        names.AddRange(_declared.Select(field => field.Name).Where(name => !_first.ContainsKey(name)));
        Schema = new RecordSchema([.. names.Select((name, ordinal) => (IDataField)new RecordField(name, ordinal))]);
        _names = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
        return GenericResult.Success();
    }

    private IGenericResult<DataRecord> Next(IGenericResult<DataRecord> record, long row)
    {
        if (record.IsFailure)
            return record;

        var values = Row(record.Value);
        return values.Keys.FirstOrDefault(name => !_names.Contains(name)) is { } outside
            ? GenericResult<DataRecord>.Failure(FileSystemConnectionLog.StreamedFileFieldsChanged(_logger, _connectionName, _container, row, outside))
            : GenericResult<DataRecord>.Success(RowListRecordSource.Record(Schema, values));
    }

    // Every field the format's cursor exposes for the row, declared or not, as the whole-file read gives it; a format with no cursor gives
    // its record's fields.
    private Dictionary<string, object?> Row(DataRecord record)
    {
        if (_source is not IRowSource rowSource)
        {
            var fromRecord = new Dictionary<string, object?>(record.FieldCount, StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < record.FieldCount; i++)
                fromRecord[record.Schema.GetFieldName(i)] = record[i];

            return fromRecord;
        }

        var cursor = rowSource.Cursor;
        var row = new Dictionary<string, object?>(cursor.FieldCount, StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < cursor.FieldCount; i++)
            row[cursor.GetFieldName(i)] = cursor.IsNull(i) ? null : cursor.GetValue(i);

        return row;
    }
}

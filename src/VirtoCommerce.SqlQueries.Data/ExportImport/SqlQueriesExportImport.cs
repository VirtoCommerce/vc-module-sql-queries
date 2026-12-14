using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.ExportImport;
using VirtoCommerce.SqlQueries.Core.Exceptions;
using VirtoCommerce.SqlQueries.Core.Models;
using VirtoCommerce.SqlQueries.Core.Services;

namespace VirtoCommerce.SqlQueries.Data.ExportImport;

public sealed class SqlQueriesExportImport(
    ISqlQueryService sqlQueryService,
    ISqlQuerySearchService sqlQuerySearchService,
    JsonSerializer jsonSerializer)
{
    private const int BatchSize = 50;

    public async Task DoExportAsync(Stream outStream, Action<ExportImportProgressInfo> progressCallback, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var progressInfo = new ExportImportProgressInfo { Description = "SQL queries are loading" };
        progressCallback(progressInfo);

        using var sw = new StreamWriter(outStream, leaveOpen: true);
        using var writer = new JsonTextWriter(sw);

        await writer.WriteStartObjectAsync();

        progressInfo.Description = "SQL queries are started to export";
        progressCallback(progressInfo);

        await writer.WritePropertyNameAsync("SqlQueries");
        await writer.WriteStartArrayAsync();

        var criteria = AbstractTypeFactory<SqlQuerySearchCriteria>.TryCreateInstance();
        criteria.Take = BatchSize;

        var processedCount = 0;

        for (criteria.Skip = 0; ; criteria.Skip += BatchSize)
        {
            var searchResult = await sqlQuerySearchService.SearchAsync(criteria);

            foreach (var query in searchResult.Results)
            {
                cancellationToken.ThrowIfCancellationRequested();

                jsonSerializer.Serialize(writer, query);
                processedCount++;
            }

            await writer.FlushAsync();

            progressInfo.Description = $"{processedCount} of {searchResult.TotalCount} SQL queries have been exported";
            progressInfo.ProcessedCount = processedCount;
            progressInfo.TotalCount = searchResult.TotalCount;
            progressCallback(progressInfo);

            if (criteria.Skip + BatchSize >= searchResult.TotalCount)
            {
                break;
            }
        }

        await writer.WriteEndArrayAsync();
        await writer.WriteEndObjectAsync();
        await writer.FlushAsync();
    }

    public async Task DoImportAsync(Stream inputStream, Action<ExportImportProgressInfo> progressCallback, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var progressInfo = new ExportImportProgressInfo();
        var configuredConnections = new HashSet<string>(
            sqlQueryService.GetDatabaseInformation().ConnectionStringNames,
            StringComparer.OrdinalIgnoreCase);

        using var streamReader = new StreamReader(inputStream, leaveOpen: true);
        using var reader = new JsonTextReader(streamReader);

        while (await reader.ReadAsync(cancellationToken))
        {
            if (reader.TokenType == JsonToken.PropertyName && reader.Value?.ToString() == "SqlQueries")
            {
                var imported = await ImportSqlQueriesArrayAsync(reader, progressInfo, progressCallback, cancellationToken);

                var errorsBefore = progressInfo.Errors.Count;
                NoteUnconfiguredConnections(imported, configuredConnections, progressInfo);
                if (progressInfo.Errors.Count > errorsBefore)
                {
                    progressCallback(progressInfo);
                }
            }
        }
    }

    private async Task<List<SqlQuery>> ImportSqlQueriesArrayAsync(JsonTextReader reader, ExportImportProgressInfo progressInfo, Action<ExportImportProgressInfo> progressCallback, CancellationToken cancellationToken)
    {
        var imported = new List<SqlQuery>();
        var skippedCount = 0;

        await reader.DeserializeArrayWithPagingAsync<SqlQuery>(
            jsonSerializer,
            BatchSize,
            async batch =>
            {
                var persistable = batch.Where(q => q is not null).ToList();
                var saved = await SaveBatchAsync(persistable, progressInfo, cancellationToken);
                imported.AddRange(saved);
                skippedCount += persistable.Count - saved.Count;
                ReportProgress(progressInfo, progressCallback, imported.Count, skippedCount);
            },
            _ => { },
            cancellationToken);

        return imported;
    }

    private async Task<IList<SqlQuery>> SaveBatchAsync(IList<SqlQuery> batch, ExportImportProgressInfo progressInfo, CancellationToken cancellationToken)
    {
        try
        {
            await sqlQueryService.SaveChangesAsync(batch);
            return batch;
        }
        catch (ConnectionStringValidationException)
        {
            var saved = new List<SqlQuery>(batch.Count);

            foreach (var query in batch)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    await sqlQueryService.SaveChangesAsync([query]);
                    saved.Add(query);
                }
                catch (ConnectionStringValidationException exception)
                {
                    progressInfo.Errors.Add($"Warning. SQL query '{query.Name}' (Id={query.Id}) was skipped: {exception.Message}");
                }
            }

            return saved;
        }
    }

    private static void NoteUnconfiguredConnections(IEnumerable<SqlQuery> imported, HashSet<string> configuredConnections, ExportImportProgressInfo progressInfo)
    {
        var groups = imported
            .GroupBy(q => q.ConnectionStringName, StringComparer.OrdinalIgnoreCase)
            .Where(g => !configuredConnections.Contains(g.Key))
            .OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase);

        foreach (var group in groups)
        {
            var count = group.Count();
            var queryWord = count == 1 ? "query uses" : "queries use";
            progressInfo.Errors.Add(
                $"Warning. Connection string '{group.Key}' is not configured on this host; " +
                $"{count} imported {queryWord} it. Re-point them in the Admin UI before the first run.");
        }
    }

    private static void ReportProgress(ExportImportProgressInfo progressInfo, Action<ExportImportProgressInfo> progressCallback, int importedCount, int skippedCount)
    {
        progressInfo.Description = skippedCount == 0
            ? $"{importedCount} SQL queries have been imported"
            : $"{importedCount} SQL queries have been imported, {skippedCount} skipped (see import result)";
        progressInfo.ProcessedCount = importedCount + skippedCount;
        progressCallback(progressInfo);
    }
}

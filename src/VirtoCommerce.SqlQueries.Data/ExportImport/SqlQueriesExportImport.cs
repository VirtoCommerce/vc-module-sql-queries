using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using VirtoCommerce.Platform.Core.Common;
using VirtoCommerce.Platform.Core.ExportImport;
using VirtoCommerce.SqlQueries.Core.Models;
using VirtoCommerce.SqlQueries.Core.Services;

namespace VirtoCommerce.SqlQueries.Data.ExportImport;

public sealed class SqlQueriesExportImport(
    ISqlQueryService sqlQueryService,
    ISqlQuerySearchService sqlQuerySearchService,
    JsonSerializer jsonSerializer,
    ILogger<SqlQueriesExportImport> logger)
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

        using var streamReader = new StreamReader(inputStream, leaveOpen: true);
        using var reader = new JsonTextReader(streamReader);

        while (await reader.ReadAsync())
        {
            if (reader.TokenType == JsonToken.PropertyName && reader.Value?.ToString() == "SqlQueries")
            {
                await ImportSqlQueriesArrayAsync(reader, progressInfo, progressCallback, cancellationToken);
            }
        }
    }

    private async Task ImportSqlQueriesArrayAsync(JsonTextReader reader, ExportImportProgressInfo progressInfo, Action<ExportImportProgressInfo> progressCallback, CancellationToken cancellationToken)
    {
        if (!await reader.ReadAsync() || reader.TokenType != JsonToken.StartArray)
        {
            return;
        }

        var importedCount = 0;
        var skippedCount = 0;
        var batch = new List<SqlQuery>(BatchSize);

        while (await reader.ReadAsync() && reader.TokenType != JsonToken.EndArray)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var query = jsonSerializer.Deserialize<SqlQuery>(reader);
            if (query == null)
            {
                continue;
            }

            batch.Add(query);

            if (batch.Count >= BatchSize)
            {
                var (imported, skipped) = await SaveBatchAsync(batch);
                importedCount += imported;
                skippedCount += skipped;
                batch.Clear();

                ReportProgress(progressInfo, progressCallback, importedCount, skippedCount);
            }
        }

        if (batch.Count > 0)
        {
            var (imported, skipped) = await SaveBatchAsync(batch);
            importedCount += imported;
            skippedCount += skipped;

            ReportProgress(progressInfo, progressCallback, importedCount, skippedCount);
        }
    }

    private async Task<(int Imported, int Skipped)> SaveBatchAsync(IList<SqlQuery> batch)
    {
        try
        {
            await sqlQueryService.SaveChangesAsync(batch);
            return (batch.Count, 0);
        }
        catch (ArgumentException)
        {
            // At least one query in the batch failed connection-string validation. Replay the batch
            // one by one so valid queries are still imported and each skipped query is logged with
            // its reason.
            var imported = 0;
            var skipped = 0;

            foreach (var query in batch)
            {
                try
                {
                    await sqlQueryService.SaveChangesAsync([query]);
                    imported++;
                }
                catch (ArgumentException exception)
                {
                    skipped++;
                    logger.LogWarning(
                        "Skipped SQL query '{QueryName}' (Id={QueryId}, ConnectionStringName='{ConnectionStringName}') during platform import: {Reason}",
                        query.Name ?? "<unnamed>",
                        query.Id ?? "<new>",
                        query.ConnectionStringName ?? "<null>",
                        exception.Message);
                }
            }

            return (imported, skipped);
        }
    }

    private static void ReportProgress(ExportImportProgressInfo progressInfo, Action<ExportImportProgressInfo> progressCallback, int importedCount, int skippedCount)
    {
        progressInfo.Description = skippedCount == 0
            ? $"{importedCount} SQL queries have been imported"
            : $"{importedCount} SQL queries have been imported, {skippedCount} skipped (see warning log)";
        progressInfo.ProcessedCount = importedCount + skippedCount;
        progressCallback(progressInfo);
    }
}

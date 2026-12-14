using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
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
        var configuredConnections = new HashSet<string>(
            sqlQueryService.GetDatabaseInformation().ConnectionStringNames,
            StringComparer.OrdinalIgnoreCase);

        using var streamReader = new StreamReader(inputStream, leaveOpen: true);
        using var reader = new JsonTextReader(streamReader);

        while (await reader.ReadAsync(cancellationToken))
        {
            if (reader.TokenType == JsonToken.PropertyName && reader.Value?.ToString() == "SqlQueries")
            {
                await ImportSqlQueriesArrayAsync(reader, progressInfo, progressCallback, configuredConnections, cancellationToken);
            }
        }
    }

    private async Task ImportSqlQueriesArrayAsync(JsonTextReader reader, ExportImportProgressInfo progressInfo, Action<ExportImportProgressInfo> progressCallback, HashSet<string> configuredConnections, CancellationToken cancellationToken)
    {
        var importedCount = 0;
        var skippedCount = 0;

        await reader.DeserializeArrayWithPagingAsync<SqlQuery>(
            jsonSerializer,
            BatchSize,
            async batch =>
            {
                var persistable = batch.Where(q => q is not null).ToList();
                var skipped = await SaveBatchAsync(persistable, progressInfo, configuredConnections, cancellationToken);
                importedCount += persistable.Count - skipped;
                skippedCount += skipped;
                ReportProgress(progressInfo, progressCallback, importedCount, skippedCount);
            },
            _ => { },
            cancellationToken);
    }

    private async Task<int> SaveBatchAsync(IList<SqlQuery> batch, ExportImportProgressInfo progressInfo, HashSet<string> configuredConnections, CancellationToken cancellationToken)
    {
        try
        {
            await sqlQueryService.SaveChangesAsync(batch);
            foreach (var query in batch)
            {
                NoteUnconfiguredConnection(query, progressInfo, configuredConnections);
            }
            return 0;
        }
        catch (ConnectionStringValidationException)
        {
            var skipped = 0;

            foreach (var query in batch)
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    await sqlQueryService.SaveChangesAsync([query]);
                    NoteUnconfiguredConnection(query, progressInfo, configuredConnections);
                }
                catch (ConnectionStringValidationException exception)
                {
                    skipped++;
                    progressInfo.Errors.Add($"Warning. SQL query '{query.Name}' (Id={query.Id}) was skipped: {exception.Message}");
                    logger.LogWarning(
                        "Skipped SQL query '{QueryName}' (Id={QueryId}, ConnectionStringName='{ConnectionStringName}') during platform import: {Reason}",
                        query.Name,
                        query.Id,
                        query.ConnectionStringName,
                        exception.Message);
                }
            }

            return skipped;
        }
    }

    private static void NoteUnconfiguredConnection(SqlQuery query, ExportImportProgressInfo progressInfo, HashSet<string> configuredConnections)
    {
        if (!configuredConnections.Contains(query.ConnectionStringName))
        {
            progressInfo.Errors.Add($"Warning. SQL query '{query.Name}' (Id={query.Id}) was imported, but connection string '{query.ConnectionStringName}' is not configured on this host. Re-point it in the Admin UI before the first run.");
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

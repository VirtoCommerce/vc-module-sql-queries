using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using VirtoCommerce.Platform.Core.ExportImport;
using VirtoCommerce.SqlQueries.Data.ExportImport;
using VirtoCommerce.SqlQueries.Tests.Fakes;
using Xunit;

namespace VirtoCommerce.SqlQueries.Tests;

[Trait("Category", "Unit")]
public class SqlQueriesExportImportTests
{
    private const string AllowedConnectionStringName = "SqlQueries.Test";
    private const string UnconfiguredConnectionStringName = "SqlQueries.NotInConfig";
    private const string DisallowedConnectionStringName = "VirtoCommerce";

    [Fact]
    public async Task DoImportAsync_MixedBatch_SkipsLegacyAndPersistsPrefixed()
    {
        // Arrange
        var (service, importer) = CreateImporter();
        using var inputStream = BuildImportStream($$"""
            {
              "SqlQueries": [
                {"Name":"legacy","Id":"q-legacy","ConnectionStringName":"{{DisallowedConnectionStringName}}","Query":"SELECT 1"},
                {"Name":"new","Id":"q-new","ConnectionStringName":"{{AllowedConnectionStringName}}","Query":"SELECT 2"}
              ]
            }
            """);
        ExportImportProgressInfo lastProgress = null;

        // Act
        await importer.DoImportAsync(inputStream, p => lastProgress = p, CancellationToken.None);

        // Assert
        var saved = Assert.Single(service.Saved);
        Assert.Equal("q-new", saved.Id);
        var error = Assert.Single(lastProgress.Errors);
        Assert.StartsWith("Warning. SQL query 'legacy' (Id=q-legacy) was skipped: ", error);
        Assert.Contains(DisallowedConnectionStringName, error);
    }

    [Fact]
    public async Task DoImportAsync_PrefixedButUnconfigured_PersistsAndNotesConnectionInImportResult()
    {
        // Arrange
        var (service, importer) = CreateImporter();
        using var inputStream = BuildImportStream($$"""
            {
              "SqlQueries": [
                {"Name":"r1","Id":"q-r1","ConnectionStringName":"{{UnconfiguredConnectionStringName}}","Query":"SELECT 1"},
                {"Name":"r2","Id":"q-r2","ConnectionStringName":"{{UnconfiguredConnectionStringName}}","Query":"SELECT 2"}
              ]
            }
            """);
        ExportImportProgressInfo lastProgress = null;

        // Act
        await importer.DoImportAsync(inputStream, p => lastProgress = p, CancellationToken.None);

        // Assert
        Assert.Equal(2, service.Saved.Count);
        var note = Assert.Single(lastProgress.Errors);
        Assert.Equal(
            $"Warning. Connection string '{UnconfiguredConnectionStringName}' is not configured on this host; " +
            "2 imported queries use it. Re-point them in the Admin UI before the first run.",
            note);
    }

    [Fact]
    public async Task DoImportAsync_LegacyAndUnconfiguredMix_SkipsLegacyAndNotesUnconfigured()
    {
        // Arrange — the legacy query trips the batch save, forcing the per-item retry. The retry must
        // persist the prefixed-but-unconfigured one, and the post-array aggregation must note its
        // connection string exactly once.
        var (service, importer) = CreateImporter();
        using var inputStream = BuildImportStream($$"""
            {
              "SqlQueries": [
                {"Name":"legacy","Id":"q-legacy","ConnectionStringName":"{{DisallowedConnectionStringName}}","Query":"SELECT 1"},
                {"Name":"restored","Id":"q-restored","ConnectionStringName":"{{UnconfiguredConnectionStringName}}","Query":"SELECT 2"}
              ]
            }
            """);
        ExportImportProgressInfo lastProgress = null;

        // Act
        await importer.DoImportAsync(inputStream, p => lastProgress = p, CancellationToken.None);

        // Assert
        var saved = Assert.Single(service.Saved);
        Assert.Equal("q-restored", saved.Id);
        Assert.Equal(2, lastProgress.Errors.Count);
        Assert.Contains(lastProgress.Errors, e => e.StartsWith("Warning. SQL query 'legacy' (Id=q-legacy) was skipped: ")
            && e.Contains(DisallowedConnectionStringName));
        Assert.Contains(lastProgress.Errors, e => e.StartsWith(
            $"Warning. Connection string '{UnconfiguredConnectionStringName}' is not configured on this host; " +
            "1 imported query uses it."));
    }

    [Fact]
    public async Task DoImportAsync_EmptyPayload_CompletesWithoutSideEffects()
    {
        // Arrange
        var (service, importer) = CreateImporter();
        using var inputStream = BuildImportStream("""{"SqlQueries":[]}""");
        var progressCalls = 0;

        // Act
        await importer.DoImportAsync(inputStream, _ => progressCalls++, CancellationToken.None);

        // Assert
        Assert.Empty(service.Saved);
        Assert.Equal(0, progressCalls);
    }

    [Fact]
    public async Task DoImportAsync_FullBatchWithLegacyFirst_SkipsOneAndReportsSummary()
    {
        // Arrange — 51 queries force one full BatchSize=50 batch (with the legacy entry) plus a one-query tail.
        const int totalQueries = 51;
        var (service, importer) = CreateImporter();
        var queries = new List<string>(totalQueries)
        {
            $$"""{"Name":"legacy","Id":"q-legacy","ConnectionStringName":"{{DisallowedConnectionStringName}}","Query":"SELECT 0"}""",
        };
        for (var i = 1; i < totalQueries; i++)
        {
            queries.Add($$"""{"Name":"q{{i}}","Id":"q-{{i}}","ConnectionStringName":"{{AllowedConnectionStringName}}","Query":"SELECT {{i}}"}""");
        }
        using var inputStream = BuildImportStream($$"""{"SqlQueries":[{{string.Join(",", queries)}}]}""");
        var progressCalls = new List<(string Description, long ProcessedCount)>();

        // Act
        await importer.DoImportAsync(inputStream, p => progressCalls.Add((p.Description, p.ProcessedCount)), CancellationToken.None);

        // Assert — the save count, the per-batch split (the arrange comment), and the summary text/count.
        Assert.Equal(totalQueries - 1, service.Saved.Count);
        Assert.DoesNotContain(service.Saved, s => s.Id == "q-legacy");
        Assert.Equal(2, progressCalls.Count);
        var lastCall = progressCalls[^1];
        Assert.Equal("50 SQL queries have been imported, 1 skipped (see import result)", lastCall.Description);
        Assert.Equal(totalQueries, lastCall.ProcessedCount);
    }

    [Fact]
    public async Task DoImportAsync_NonValidationArgumentExceptionOnBatch_BubblesWithoutPerItemRetry()
    {
        // Arrange — the fake throws ArgumentException only for the multi-item batch call; a widened outer
        // catch would catch it, retry one-by-one, and persist both queries. The narrow catch bubbles instead.
        var (service, importer) = CreateImporter();
        service.ThrowOnSave = new ArgumentException("boom");
        service.ThrowWhen = models => models.Count > 1;
        using var inputStream = BuildImportStream($$"""
            {
              "SqlQueries": [
                {"Name":"a","Id":"q-a","ConnectionStringName":"{{AllowedConnectionStringName}}","Query":"SELECT 1"},
                {"Name":"b","Id":"q-b","ConnectionStringName":"{{AllowedConnectionStringName}}","Query":"SELECT 2"}
              ]
            }
            """);

        // Act
        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => importer.DoImportAsync(inputStream, _ => { }, CancellationToken.None));

        // Assert
        Assert.Same(service.ThrowOnSave, exception);
    }

    private static (ImportIntegrationSqlQueryService Service, SqlQueriesExportImport Importer) CreateImporter()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                [$"ConnectionStrings:{AllowedConnectionStringName}"] = "Server=test;",
            })
            .Build();

        var service = new ImportIntegrationSqlQueryService(configuration);
        var importer = new SqlQueriesExportImport(
            service,
            sqlQuerySearchService: null,
            JsonSerializer.CreateDefault());
        return (service, importer);
    }

    private static MemoryStream BuildImportStream(string json)
    {
        return new MemoryStream(Encoding.UTF8.GetBytes(json));
    }
}

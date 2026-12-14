using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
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
        Assert.Contains("q-legacy", error);
        Assert.Contains("legacy", error);
    }

    [Fact]
    public async Task DoImportAsync_PrefixedButUnconfigured_PersistsAndWarnsInImportResult()
    {
        // Arrange
        var (service, importer) = CreateImporter();
        using var inputStream = BuildImportStream($$"""
            {"SqlQueries":[{"Name":"restored","Id":"q-restored","ConnectionStringName":"{{UnconfiguredConnectionStringName}}","Query":"SELECT 1"}]}
            """);
        ExportImportProgressInfo lastProgress = null;

        // Act
        await importer.DoImportAsync(inputStream, p => lastProgress = p, CancellationToken.None);

        // Assert
        var saved = Assert.Single(service.Saved);
        Assert.Equal("q-restored", saved.Id);
        var warning = Assert.Single(lastProgress.Errors);
        Assert.Contains("q-restored", warning);
        Assert.Contains(UnconfiguredConnectionStringName, warning);
        Assert.Contains("not configured", warning);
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
    public async Task DoImportAsync_FullBatchWithLegacyFirst_SkipsOneAndPersistsRest()
    {
        // Arrange — 51 queries forces one full BatchSize=50 batch (with the legacy entry) plus a one-query tail.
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
        ExportImportProgressInfo lastProgress = null;

        // Act
        await importer.DoImportAsync(inputStream, p => lastProgress = p, CancellationToken.None);

        // Assert
        Assert.Equal(totalQueries - 1, service.Saved.Count);
        Assert.DoesNotContain(service.Saved, s => s.Id == "q-legacy");
        var error = Assert.Single(lastProgress.Errors);
        Assert.Contains("q-legacy", error);
    }

    [Fact]
    public async Task DoImportAsync_NonValidationArgumentException_IsNotCaught()
    {
        // Arrange
        var (service, importer) = CreateImporter();
        service.ThrowOnSave = new ArgumentException("boom");
        using var inputStream = BuildImportStream($$"""{"SqlQueries":[{"Name":"q","ConnectionStringName":"{{AllowedConnectionStringName}}","Query":"SELECT 1"}]}""");

        // Act
        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => importer.DoImportAsync(inputStream, _ => { }, CancellationToken.None));

        // Assert
        Assert.Equal("boom", exception.Message);
        Assert.Empty(service.Saved);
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
            JsonSerializer.CreateDefault(),
            NullLogger<SqlQueriesExportImport>.Instance);
        return (service, importer);
    }

    private static MemoryStream BuildImportStream(string json)
    {
        return new MemoryStream(Encoding.UTF8.GetBytes(json));
    }
}

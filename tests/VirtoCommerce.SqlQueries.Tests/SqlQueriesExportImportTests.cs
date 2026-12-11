using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using VirtoCommerce.SqlQueries.Data.ExportImport;
using VirtoCommerce.SqlQueries.Tests.Fakes;
using Xunit;

namespace VirtoCommerce.SqlQueries.Tests;

[Trait("Category", "Unit")]
public class SqlQueriesExportImportTests
{
    private const string AllowedConnectionStringName = "SqlQueries.Test";
    private const string DisallowedConnectionStringName = "VirtoCommerce";

    [Fact]
    public async Task DoImportAsync_AllowedConnectionString_PersistsWithoutWarnings()
    {
        // Arrange
        var service = CreateService();
        var logger = new RecordingLogger<SqlQueriesExportImport>();
        var exportImport = new SqlQueriesExportImport(service, sqlQuerySearchService: null, JsonSerializer.CreateDefault(), logger);
        using var inputStream = BuildImportStream($$"""{"SqlQueries":[{"Name":"ok","ConnectionStringName":"{{AllowedConnectionStringName}}","Query":"SELECT 1"}]}""");

        // Act
        await exportImport.DoImportAsync(inputStream, _ => { }, CancellationToken.None);

        // Assert
        Assert.Single(service.Saved);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task DoImportAsync_DisallowedConnectionString_IsSkippedAndLogged()
    {
        // Arrange
        var service = CreateService();
        var logger = new RecordingLogger<SqlQueriesExportImport>();
        var exportImport = new SqlQueriesExportImport(service, sqlQuerySearchService: null, JsonSerializer.CreateDefault(), logger);
        using var inputStream = BuildImportStream($$"""{"SqlQueries":[{"Name":"legacy","Id":"q1","ConnectionStringName":"{{DisallowedConnectionStringName}}","Query":"SELECT 1"}]}""");

        // Act
        await exportImport.DoImportAsync(inputStream, _ => { }, CancellationToken.None);

        // Assert
        Assert.Empty(service.Saved);
        var warning = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains("legacy", warning.Message);
        Assert.Contains("q1", warning.Message);
        Assert.Contains(DisallowedConnectionStringName, warning.Message);
    }

    [Fact]
    public async Task DoImportAsync_MixedBatch_SkipsInvalidAndPersistsValid()
    {
        // Arrange
        var service = CreateService();
        var logger = new RecordingLogger<SqlQueriesExportImport>();
        var exportImport = new SqlQueriesExportImport(service, sqlQuerySearchService: null, JsonSerializer.CreateDefault(), logger);
        var progressDescriptions = new List<string>();
        using var inputStream = BuildImportStream($$"""
            {
              "SqlQueries": [
                {"Name":"bad","Id":"q-bad","ConnectionStringName":"{{DisallowedConnectionStringName}}","Query":"SELECT 1"},
                {"Name":"ok","Id":"q-ok","ConnectionStringName":"{{AllowedConnectionStringName}}","Query":"SELECT 2"}
              ]
            }
            """);

        // Act
        await exportImport.DoImportAsync(inputStream, p => progressDescriptions.Add(p.Description), CancellationToken.None);

        // Assert
        var saved = Assert.Single(service.Saved);
        Assert.Equal("q-ok", saved.Id);
        var warning = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains("bad", warning.Message);
        Assert.Contains("1 SQL queries have been imported, 1 skipped", progressDescriptions.Last());
    }

    [Fact]
    public async Task DoImportAsync_EmptyPayload_CompletesWithoutLogging()
    {
        // Arrange
        var service = CreateService();
        var logger = new RecordingLogger<SqlQueriesExportImport>();
        var exportImport = new SqlQueriesExportImport(service, sqlQuerySearchService: null, JsonSerializer.CreateDefault(), logger);
        using var inputStream = BuildImportStream("""{"SqlQueries":[]}""");

        // Act
        await exportImport.DoImportAsync(inputStream, _ => { }, CancellationToken.None);

        // Assert
        Assert.Empty(service.Saved);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task DoImportAsync_RealServiceValidation_SkipsLegacyAndPersistsPrefixed()
    {
        // Arrange
        var service = CreateIntegrationService();
        var logger = new RecordingLogger<SqlQueriesExportImport>();
        var exportImport = new SqlQueriesExportImport(service, sqlQuerySearchService: null, JsonSerializer.CreateDefault(), logger);
        using var inputStream = BuildImportStream($$"""
            {
              "SqlQueries": [
                {"Name":"legacy","Id":"q-legacy","ConnectionStringName":"{{DisallowedConnectionStringName}}","Query":"SELECT 1"},
                {"Name":"new","Id":"q-new","ConnectionStringName":"{{AllowedConnectionStringName}}","Query":"SELECT 2"}
              ]
            }
            """);

        // Act
        await exportImport.DoImportAsync(inputStream, _ => { }, CancellationToken.None);

        // Assert
        var saved = Assert.Single(service.Saved);
        Assert.Equal("q-new", saved.Id);
        var warning = Assert.Single(logger.Entries);
        Assert.Contains("legacy", warning.Message);
        Assert.Contains(DisallowedConnectionStringName, warning.Message);
    }

    [Fact]
    public async Task DoImportAsync_RealServiceValidation_PersistsPrefixedUnknownConnectionString()
    {
        // Arrange
        var service = CreateIntegrationService();
        var logger = new RecordingLogger<SqlQueriesExportImport>();
        var exportImport = new SqlQueriesExportImport(service, sqlQuerySearchService: null, JsonSerializer.CreateDefault(), logger);
        using var inputStream = BuildImportStream("""
            {"SqlQueries":[{"Name":"restored","Id":"q-restored","ConnectionStringName":"SqlQueries.NotInConfig","Query":"SELECT 1"}]}
            """);

        // Act
        await exportImport.DoImportAsync(inputStream, _ => { }, CancellationToken.None);

        // Assert
        var saved = Assert.Single(service.Saved);
        Assert.Equal("q-restored", saved.Id);
        Assert.Empty(logger.Entries);
    }

    private static RecordingSqlQueryService CreateService()
    {
        var service = new RecordingSqlQueryService();
        service.DisallowedConnectionStringNames.Add(DisallowedConnectionStringName);
        return service;
    }

    private static ImportIntegrationSqlQueryService CreateIntegrationService()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                [$"ConnectionStrings:{AllowedConnectionStringName}"] = "Server=test;",
            })
            .Build();

        return new ImportIntegrationSqlQueryService(configuration);
    }

    private static MemoryStream BuildImportStream(string json)
    {
        return new MemoryStream(Encoding.UTF8.GetBytes(json));
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using VirtoCommerce.Platform.Core.ExportImport;
using VirtoCommerce.SqlQueries.Core;
using VirtoCommerce.SqlQueries.Data.ExportImport;
using VirtoCommerce.SqlQueries.Tests.Fakes;
using Xunit;

namespace VirtoCommerce.SqlQueries.Tests;

[Trait("Category", "Unit")]
public class SqlQueriesExportImportTests
{
    private const string AllowedConnectionStringName = "SqlQueries.Test";

    [Fact]
    public async Task DoImportAsync_DisallowedConnectionString_Throws()
    {
        // Arrange
        var service = CreateService();
        var exportImport = new SqlQueriesExportImport(service, sqlQuerySearchService: null, JsonSerializer.CreateDefault());
        using var inputStream = BuildImportStream("""{"SqlQueries":[{"ConnectionStringName":"VirtoCommerce","Query":"SELECT 1"}]}""");

        // Act
        var act = () => exportImport.DoImportAsync(inputStream, _ => { }, CancellationToken.None);

        // Assert
        await Assert.ThrowsAnyAsync<ArgumentException>(act);
    }

    private static TestSqlQueryService CreateService()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                [$"ConnectionStrings:{AllowedConnectionStringName}"] = "Server=fake",
                ["ConnectionStrings:VirtoCommerce"] = "Server=main",
            })
            .Build();

        return new TestSqlQueryService(new RecordingDbConnection(), configuration, new FakeSettingsManager(ModuleConstants.Settings.General.DefaultCommandTimeout));
    }

    private static MemoryStream BuildImportStream(string json)
    {
        return new MemoryStream(Encoding.UTF8.GetBytes(json));
    }
}

using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using VirtoCommerce.SqlQueries.Core;
using VirtoCommerce.SqlQueries.Core.Models;
using VirtoCommerce.SqlQueries.Data.Services;
using VirtoCommerce.SqlQueries.Tests.Fakes;
using Xunit;

namespace VirtoCommerce.SqlQueries.Tests;

[Trait("Category", "Unit")]
public class SqlQueryServiceCommandTimeoutTests
{
    private const string ConnectionStringName = "SqlQueries.Test";

    [Fact]
    public async Task ExecuteQuery_UsesConfiguredCommandTimeout()
    {
        // Arrange
        var connection = new RecordingDbConnection();
        var service = CreateService(connection, configuredTimeout: 120);

        // Act
        await service.ExecuteQuery(new SqlQueryPreviewRequest { Query = "SELECT 1", ConnectionStringName = ConnectionStringName });

        // Assert
        Assert.Equal(120, connection.LastCommand.CommandTimeout);
    }

    [Fact]
    public async Task GenerateReport_UsesConfiguredCommandTimeout()
    {
        // Arrange
        var connection = new RecordingDbConnection();
        var service = CreateService(connection, configuredTimeout: 120);
        var query = new SqlQuery { Query = "SELECT 1", ConnectionStringName = ConnectionStringName };

        // Act
        await service.GenerateReport(query, [], FakeReportGenerator.ReportFormat, new SqlQueryReportContext());

        // Assert
        Assert.Equal(120, connection.LastCommand.CommandTimeout);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task ExecuteQuery_MissingOrNonPositiveSetting_FallsBackToDefaultTimeout(int? configuredTimeout)
    {
        // Arrange
        var connection = new RecordingDbConnection();
        var service = CreateService(connection, configuredTimeout);

        // Act
        await service.ExecuteQuery(new SqlQueryPreviewRequest { Query = "SELECT 1", ConnectionStringName = ConnectionStringName });

        // Assert
        Assert.Equal(ModuleConstants.Settings.General.DefaultCommandTimeout, connection.LastCommand.CommandTimeout);
    }

    private static TestSqlQueryService CreateService(RecordingDbConnection connection, int? configuredTimeout)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                [$"ConnectionStrings:{ConnectionStringName}"] = "Server=fake",
            })
            .Build();

        return new TestSqlQueryService(connection, configuration, new FakeSettingsManager(configuredTimeout), new FakeLogger<SqlQueryService>());
    }
}

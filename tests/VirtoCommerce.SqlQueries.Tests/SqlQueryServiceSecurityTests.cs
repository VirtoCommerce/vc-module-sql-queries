using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using VirtoCommerce.SqlQueries.Core;
using VirtoCommerce.SqlQueries.Core.Models;
using VirtoCommerce.SqlQueries.Tests.Fakes;
using Xunit;

namespace VirtoCommerce.SqlQueries.Tests;

[Trait("Category", "Unit")]
public class SqlQueryServiceSecurityTests
{
    private const string AllowedConnectionStringName = "SqlQueries.Test";

    [Fact]
    public async Task GenerateReport_NonSqlQueriesConnectionString_Throws()
    {
        // Arrange
        var connection = new RecordingDbConnection();
        var service = CreateService(connection);
        var query = new SqlQuery { Query = "SELECT 1", ConnectionStringName = "VirtoCommerce" };

        // Act
        var act = () => service.GenerateReport(query, [], FakeReportGenerator.ReportFormat, new SqlQueryReportContext());

        // Assert
        await Assert.ThrowsAsync<ArgumentException>(act);
    }

    [Fact]
    public async Task GenerateReport_UnknownSqlQueriesConnectionString_Throws()
    {
        // Arrange
        var connection = new RecordingDbConnection();
        var service = CreateService(connection);
        var query = new SqlQuery { Query = "SELECT 1", ConnectionStringName = "SqlQueries.Unknown" };

        // Act
        var act = () => service.GenerateReport(query, [], FakeReportGenerator.ReportFormat, new SqlQueryReportContext());

        // Assert
        await Assert.ThrowsAsync<ArgumentException>(act);
    }

    [Fact]
    public async Task GenerateReport_RollsBackTransactionAndNeverCommits()
    {
        // Arrange
        var connection = new RecordingDbConnection();
        var service = CreateService(connection);
        var query = new SqlQuery { Query = "SELECT 1", ConnectionStringName = AllowedConnectionStringName };

        // Act
        await service.GenerateReport(query, [], FakeReportGenerator.ReportFormat, new SqlQueryReportContext());

        // Assert
        var transaction = Assert.Single(connection.Transactions);
        Assert.True(transaction.RolledBack);
        Assert.False(transaction.Committed);
    }

    [Fact]
    public async Task GenerateReport_SetsTransactionOnCommand()
    {
        // Arrange
        var connection = new RecordingDbConnection();
        var service = CreateService(connection);
        var query = new SqlQuery { Query = "SELECT 1", ConnectionStringName = AllowedConnectionStringName };

        // Act
        await service.GenerateReport(query, [], FakeReportGenerator.ReportFormat, new SqlQueryReportContext());

        // Assert
        Assert.NotNull(connection.LastCommand.Transaction);
    }

    [Fact]
    public async Task ExecuteQuery_NonSqlQueriesConnectionString_Throws()
    {
        // Arrange
        var connection = new RecordingDbConnection();
        var service = CreateService(connection);
        var request = new SqlQueryPreviewRequest { Query = "SELECT 1", ConnectionStringName = "VirtoCommerce" };

        // Act
        var act = () => service.ExecuteQuery(request);

        // Assert
        await Assert.ThrowsAsync<ArgumentException>(act);
    }

    [Fact]
    public async Task ExecuteQuery_RollsBackTransactionAndNeverCommits()
    {
        // Arrange
        var connection = new RecordingDbConnection();
        var service = CreateService(connection);
        var request = new SqlQueryPreviewRequest { Query = "SELECT 1", ConnectionStringName = AllowedConnectionStringName };

        // Act
        await service.ExecuteQuery(request);

        // Assert
        var transaction = Assert.Single(connection.Transactions);
        Assert.True(transaction.RolledBack);
        Assert.False(transaction.Committed);
    }

    [Fact]
    public async Task SaveChangesAsync_NonSqlQueriesConnectionString_Throws()
    {
        // Arrange
        var connection = new RecordingDbConnection();
        var service = CreateService(connection);
        var query = new SqlQuery { Query = "SELECT 1", ConnectionStringName = "VirtoCommerce" };

        // Act
        var act = () => service.SaveChangesAsync([query]);

        // Assert
        await Assert.ThrowsAsync<ArgumentException>(act);
    }

    [Fact]
    public async Task SaveChangesAsync_UnknownSqlQueriesConnectionString_Throws()
    {
        // Arrange
        var connection = new RecordingDbConnection();
        var service = CreateService(connection);
        var query = new SqlQuery { Query = "SELECT 1", ConnectionStringName = "SqlQueries.Unknown" };

        // Act
        var act = () => service.SaveChangesAsync([query]);

        // Assert
        await Assert.ThrowsAsync<ArgumentException>(act);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SaveChangesAsync_MissingConnectionString_Throws(string connectionStringName)
    {
        // Arrange
        var connection = new RecordingDbConnection();
        var service = CreateService(connection);
        var query = new SqlQuery { Query = "SELECT 1", ConnectionStringName = connectionStringName };

        // Act
        var act = () => service.SaveChangesAsync([query]);

        // Assert
        await Assert.ThrowsAnyAsync<ArgumentException>(act);
    }

    [Fact]
    public async Task SaveChangesAsync_AllowedConnectionString_PassesValidation()
    {
        // Arrange
        var connection = new RecordingDbConnection();
        var service = CreateService(connection);
        var query = new SqlQuery { Query = "SELECT 1", ConnectionStringName = AllowedConnectionStringName };

        // Act
        var exception = await Record.ExceptionAsync(() => service.SaveChangesAsync([query]));

        // Assert
        Assert.IsNotType<ArgumentException>(exception);
    }

    [Fact]
    public async Task GenerateReport_CommandThrows_StillRollsBackTransactionAndSurfacesOriginalError()
    {
        // Arrange
        var connection = new RecordingDbConnection { ThrowOnExecute = true };
        var service = CreateService(connection);
        var query = new SqlQuery { Query = "SELECT 1", ConnectionStringName = AllowedConnectionStringName };

        // Act
        var act = () => service.GenerateReport(query, [], FakeReportGenerator.ReportFormat, new SqlQueryReportContext());

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(act);
        var transaction = Assert.Single(connection.Transactions);
        Assert.True(transaction.RolledBack);
        Assert.False(transaction.Committed);
    }

    [Fact]
    public async Task ExecuteQuery_CommandThrows_StillRollsBackTransactionAndSurfacesOriginalError()
    {
        // Arrange
        var connection = new RecordingDbConnection { ThrowOnExecute = true };
        var service = CreateService(connection);
        var request = new SqlQueryPreviewRequest { Query = "SELECT 1", ConnectionStringName = AllowedConnectionStringName };

        // Act
        var act = () => service.ExecuteQuery(request);

        // Assert
        await Assert.ThrowsAsync<InvalidOperationException>(act);
        var transaction = Assert.Single(connection.Transactions);
        Assert.True(transaction.RolledBack);
        Assert.False(transaction.Committed);
    }

    [Fact]
    public async Task GenerateReport_RollbackThrows_SwallowsAndReturnsReport()
    {
        // Arrange
        var connection = new RecordingDbConnection { ThrowOnRollback = true };
        var service = CreateService(connection);
        var query = new SqlQuery { Query = "SELECT 1", ConnectionStringName = AllowedConnectionStringName };

        // Act
        var report = await service.GenerateReport(query, [], FakeReportGenerator.ReportFormat, new SqlQueryReportContext());

        // Assert
        Assert.NotNull(report);
        Assert.Equal(FakeReportGenerator.ContentTypeValue, report.ContentType);
    }

    [Fact]
    public async Task ExecuteQuery_RollbackThrows_SwallowsAndReturnsResult()
    {
        // Arrange
        var connection = new RecordingDbConnection { ThrowOnRollback = true };
        var service = CreateService(connection);
        var request = new SqlQueryPreviewRequest { Query = "SELECT 1", ConnectionStringName = AllowedConnectionStringName };

        // Act
        var result = await service.ExecuteQuery(request);

        // Assert
        Assert.NotNull(result);
        Assert.Single(result.Columns);
    }

    private static TestSqlQueryService CreateService(RecordingDbConnection connection)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string>
            {
                [$"ConnectionStrings:{AllowedConnectionStringName}"] = "Server=fake",
                ["ConnectionStrings:VirtoCommerce"] = "Server=main",
            })
            .Build();

        return new TestSqlQueryService(connection, configuration, new FakeSettingsManager(ModuleConstants.Settings.General.DefaultCommandTimeout));
    }
}

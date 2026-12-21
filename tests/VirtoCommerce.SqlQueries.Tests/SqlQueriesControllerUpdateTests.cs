using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using VirtoCommerce.SqlQueries.Core.Models;
using VirtoCommerce.SqlQueries.Core.Services;
using VirtoCommerce.SqlQueries.Web.Controllers.Api;
using Xunit;

namespace VirtoCommerce.SqlQueries.Tests;

/// <summary>
/// PUT changes an existing SQL query only; creating one is the create endpoint's job and needs the create permission.
/// </summary>
[Trait("Category", "Unit")]
public class SqlQueriesControllerUpdateTests
{
    [Theory]
    [InlineData("unknown-query-id")]
    [InlineData(null)]
    [InlineData("")]
    public async Task Update_QueryThatDoesNotExist_ReturnsNotFound_AndDoesNotSave(string id)
    {
        // Arrange
        var service = new StoredSqlQueryService();
        var controller = new SqlQueriesController(service, sqlQuerySearchService: null, authorizationService: null);

        // Act
        var result = await controller.Update(new SqlQuery { Id = id, Name = "new", ConnectionStringName = "SqlQueries.Test", Query = "SELECT 1" });

        // Assert
        Assert.IsType<NotFoundResult>(result.Result);
        Assert.Empty(service.Saved);
    }

    [Fact]
    public async Task Update_ExistingQuery_Saves()
    {
        // Arrange
        var service = new StoredSqlQueryService(new SqlQuery { Id = "q1" });
        var controller = new SqlQueriesController(service, sqlQuerySearchService: null, authorizationService: null);
        var query = new SqlQuery { Id = "q1", Name = "changed", ConnectionStringName = "SqlQueries.Test", Query = "SELECT 2" };

        // Act
        var result = await controller.Update(query);

        // Assert
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(query, ok.Value);
        Assert.Same(query, Assert.Single(service.Saved));
    }

    private sealed class StoredSqlQueryService(params SqlQuery[] stored) : ISqlQueryService
    {
        public List<SqlQuery> Saved { get; } = [];

        public Task<IList<SqlQuery>> GetAsync(IList<string> ids, string responseGroup = null, bool clone = true)
        {
            IList<SqlQuery> result = stored.Where(x => ids.Contains(x.Id)).ToList();
            return Task.FromResult(result);
        }

        public Task SaveChangesAsync(IList<SqlQuery> models)
        {
            Saved.AddRange(models);
            return Task.CompletedTask;
        }

        public Task DeleteAsync(IList<string> ids, bool softDelete = false) => throw new NotSupportedException();
        public Task<SqlQueryReport> GenerateReport(SqlQuery query, IList<SqlQueryParameter> parameters, string format, SqlQueryReportContext context) => throw new NotSupportedException();
        public Task<SqlQueryExecuteResult> ExecuteQuery(SqlQueryPreviewRequest request) => throw new NotSupportedException();
        public IList<string> GetFormats() => throw new NotSupportedException();
        public DatabaseInformation GetDatabaseInformation() => throw new NotSupportedException();
    }
}

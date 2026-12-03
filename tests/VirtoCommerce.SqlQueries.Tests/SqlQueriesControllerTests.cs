using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using VirtoCommerce.SqlQueries.Core.Models;
using VirtoCommerce.SqlQueries.Tests.Fakes;
using VirtoCommerce.SqlQueries.Web.Controllers.Api;
using Xunit;

namespace VirtoCommerce.SqlQueries.Tests;

[Trait("Category", "Unit")]
public class SqlQueriesControllerTests
{
    [Fact]
    public async Task Create_WithClientSuppliedId_ResetsIdBeforeSave()
    {
        // Arrange
        var service = new RecordingSqlQueryService();
        var controller = new SqlQueriesController(service, sqlQuerySearchService: null, authorizationService: null);
        var query = new SqlQuery
        {
            Id = "existing-query-id",
            Name = "attacker",
            ConnectionStringName = "SqlQueries.Test",
            Query = "SELECT 1",
        };

        // Act
        var result = await controller.Create(query);

        // Assert
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var returned = Assert.IsType<SqlQuery>(ok.Value);
        Assert.Null(returned.Id);
        var saved = Assert.Single(service.Saved);
        Assert.Null(saved.Id);
    }

    [Fact]
    public async Task Create_WithoutId_SavesQuery()
    {
        // Arrange
        var service = new RecordingSqlQueryService();
        var controller = new SqlQueriesController(service, sqlQuerySearchService: null, authorizationService: null);
        var query = new SqlQuery
        {
            Name = "legit",
            ConnectionStringName = "SqlQueries.Test",
            Query = "SELECT 1",
        };

        // Act
        var result = await controller.Create(query);

        // Assert
        var ok = Assert.IsType<OkObjectResult>(result.Result);
        var returned = Assert.IsType<SqlQuery>(ok.Value);
        Assert.Null(returned.Id);
        Assert.Single(service.Saved);
    }

    [Fact]
    public async Task Create_WithNullBody_ReturnsBadRequest()
    {
        // Arrange
        var service = new RecordingSqlQueryService();
        var controller = new SqlQueriesController(service, sqlQuerySearchService: null, authorizationService: null);

        // Act
        var result = await controller.Create(query: null);

        // Assert
        Assert.IsType<BadRequestResult>(result.Result);
        Assert.Empty(service.Saved);
    }

    [Fact]
    public async Task Update_WithNullBody_ReturnsBadRequest()
    {
        // Arrange
        var service = new RecordingSqlQueryService();
        var controller = new SqlQueriesController(service, sqlQuerySearchService: null, authorizationService: null);

        // Act
        var result = await controller.Update(query: null);

        // Assert
        Assert.IsType<BadRequestResult>(result.Result);
        Assert.Empty(service.Saved);
    }
}

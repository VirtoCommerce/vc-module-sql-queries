using System.Threading.Tasks;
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
        Assert.Null(result.Id);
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
        Assert.Null(result.Id);
        Assert.Single(service.Saved);
    }
}

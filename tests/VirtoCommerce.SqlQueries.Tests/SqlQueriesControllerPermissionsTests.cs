using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Routing;
using VirtoCommerce.SqlQueries.Web.Controllers.Api;
using Xunit;

namespace VirtoCommerce.SqlQueries.Tests;

[Trait("Category", "Unit")]
public class SqlQueriesControllerPermissionsTests
{
    private const string PermissionPrefix = "sql-queries:";

    [Fact]
    public void EveryPublicAction_HasAuthorizeWithSqlQueriesPermission()
    {
        // Arrange
        var actionMethods = typeof(SqlQueriesController)
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.GetCustomAttributes<HttpMethodAttribute>(inherit: true).Any())
            .ToArray();

        // Act — collect every action whose method-level [Authorize] attributes don't all target a sql-queries:* policy.
        var offenders = actionMethods
            .Where(method =>
            {
                var policies = method.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Select(a => a.Policy).ToArray();
                return policies.Length == 0 || policies.Any(p => string.IsNullOrEmpty(p) || !p.StartsWith(PermissionPrefix));
            })
            .Select(method => method.Name)
            .ToArray();

        // Assert
        Assert.True(actionMethods.Length > 0, "Reflection produced no action methods — the test binding is broken, not the controller.");
        Assert.Empty(offenders);
    }
}

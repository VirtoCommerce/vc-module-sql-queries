using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Routing;
using VirtoCommerce.SqlQueries.Web.Controllers.Api;
using Xunit;
using Permissions = VirtoCommerce.SqlQueries.Core.ModuleConstants.Security.Permissions;

namespace VirtoCommerce.SqlQueries.Tests;

[Trait("Category", "Unit")]
public class SqlQueriesControllerPermissionsTests
{
    [Fact]
    public void EveryPublicAction_RequiresRegisteredSqlQueriesPermission()
    {
        // Arrange
        var controller = typeof(SqlQueriesController);
        var actionMethods = controller
            .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(method => method.GetCustomAttributes<HttpMethodAttribute>(inherit: true).Any())
            .ToArray();

        // Act — the class-level [Authorize] is what limits the controller to backend users (storefront
        // customers fail the platform's default policy). Each action must then target a permission the
        // module actually registered: a misspelled policy has no handler and the request fails at run time.
        var controllerAuthorized = controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true).Any();
        var controllerAllowsAnonymous = controller.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true).Any();

        var offenders = actionMethods
            .Where(method =>
            {
                if (method.GetCustomAttributes<AllowAnonymousAttribute>(inherit: true).Any())
                {
                    return true;
                }

                var policies = method.GetCustomAttributes<AuthorizeAttribute>(inherit: true)
                    .Select(attribute => attribute.Policy)
                    .ToArray();
                return policies.Length == 0 || policies.Except(Permissions.AllPermissions).Any();
            })
            .Select(method => method.Name)
            .ToArray();

        // Assert
        Assert.True(actionMethods.Length > 0, "Reflection produced no action methods — the test binding is broken, not the controller.");
        Assert.True(controllerAuthorized, "Controller is missing class-level [Authorize] that restricts it to backend users.");
        Assert.False(controllerAllowsAnonymous, "Controller is marked [AllowAnonymous], which would override every per-action [Authorize].");
        Assert.Empty(offenders);
    }
}

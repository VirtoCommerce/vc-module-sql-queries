using System;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using VirtoCommerce.SqlQueries.Web.Controllers.Api;
using Xunit;

namespace VirtoCommerce.SqlQueries.Tests;

[Trait("Category", "Unit")]
public class ArgumentExceptionBadRequestFilterTests
{
    [Fact]
    public void OnException_ArgumentException_SetsBadRequestWithMessage()
    {
        // Arrange
        var filter = new ArgumentExceptionBadRequestFilterAttribute();
        var context = CreateContext(new ArgumentException("Connection string 'VirtoCommerce' is not available."));

        // Act
        filter.OnException(context);

        // Assert
        Assert.True(context.ExceptionHandled);
        var badRequest = Assert.IsType<BadRequestObjectResult>(context.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, badRequest.StatusCode);
        Assert.Equal("Connection string 'VirtoCommerce' is not available.", ReadMessage(badRequest.Value));
    }

    [Fact]
    public void OnException_ArgumentNullException_SetsBadRequestWithMessage()
    {
        // Arrange
        var filter = new ArgumentExceptionBadRequestFilterAttribute();
        var context = CreateContext(new ArgumentNullException("query"));

        // Act
        filter.OnException(context);

        // Assert
        Assert.True(context.ExceptionHandled);
        var badRequest = Assert.IsType<BadRequestObjectResult>(context.Result);
        Assert.False(string.IsNullOrEmpty(ReadMessage(badRequest.Value)));
    }

    [Fact]
    public void OnException_OtherException_LeavesContextUnhandled()
    {
        // Arrange
        var filter = new ArgumentExceptionBadRequestFilterAttribute();
        var context = CreateContext(new InvalidOperationException("boom"));

        // Act
        filter.OnException(context);

        // Assert
        Assert.False(context.ExceptionHandled);
        Assert.Null(context.Result);
    }

    private static ExceptionContext CreateContext(Exception exception)
    {
        var actionContext = new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor());
        return new ExceptionContext(actionContext, [])
        {
            Exception = exception,
        };
    }

    private static string ReadMessage(object payload)
    {
        return payload?.GetType().GetProperty("message")?.GetValue(payload) as string;
    }
}

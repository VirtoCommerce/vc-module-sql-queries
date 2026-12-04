using System;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace VirtoCommerce.SqlQueries.Web.Controllers.Api;

public sealed class ArgumentExceptionBadRequestFilterAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        if (context.Exception is ArgumentException exception)
        {
            context.Result = new BadRequestObjectResult(new { message = exception.Message });
            context.ExceptionHandled = true;
        }
    }
}

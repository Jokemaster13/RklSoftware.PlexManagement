using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;

namespace RKLSoftware.PlexManagement.Web.Filters;

public sealed class JsonAntiforgeryFailureFilter : IAlwaysRunResultFilter
{
    private readonly ILogger<JsonAntiforgeryFailureFilter> _logger;

    public JsonAntiforgeryFailureFilter(ILogger<JsonAntiforgeryFailureFilter> logger)
    {
        _logger = logger;
    }

    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is not IAntiforgeryValidationFailedResult)
        {
            return;
        }

        var request = context.HttpContext.Request;
        _logger.LogWarning(
            "Anti-forgery failed for {Method} {Path} https={IsHttps}",
            request.Method,
            request.Path.Value,
            request.IsHttps);

        if (request.Path.StartsWithSegments("/api"))
        {
            context.Result = new JsonResult(new { error = "csrf" })
            {
                StatusCode = StatusCodes.Status400BadRequest
            };
        }
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
    }
}

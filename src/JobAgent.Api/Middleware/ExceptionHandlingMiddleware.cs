using System.Net;
using System.Text.Json;
using JobAgent.Application.Common;

namespace JobAgent.Api.Middleware;

public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleAsync(context, ex);
        }
    }

    private async Task HandleAsync(HttpContext context, Exception exception)
    {
        var (status, payload) = exception switch
        {
            ValidationAppException validation => (
                HttpStatusCode.BadRequest,
                (object)new { message = validation.Message, errors = validation.Errors }),
            NotFoundException notFound => (
                HttpStatusCode.NotFound,
                new { message = notFound.Message }),
            ConflictException conflict => (
                HttpStatusCode.Conflict,
                new { message = conflict.Message }),
            _ => (
                HttpStatusCode.InternalServerError,
                new { message = "An unexpected error occurred.", traceId = context.TraceIdentifier })
        };

        if ((int)status >= 500)
        {
            _logger.LogError(exception, "Unhandled exception");
        }
        else
        {
            _logger.LogWarning(exception, "Handled application exception");
        }

        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)status;
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
    }
}

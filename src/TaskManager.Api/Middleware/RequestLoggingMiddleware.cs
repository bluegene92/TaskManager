using System.Diagnostics;

namespace TaskManager.Api.Middleware;

public class RequestLoggingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<RequestLoggingMiddleware> _logger;

    public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var method = context.Request.Method;
        var path = context.Request.Path;
        var query = context.Request.QueryString.Value;
        var headers = context.Request.Headers;

        _logger.LogInformation(@"Request: 
        {Method} {Path} {Query} {Headers}", 
        method, path, query, headers);
        
        var stopwatch = Stopwatch.StartNew();
        await _next(context);
        stopwatch.Stop();

        long elapsed = stopwatch.ElapsedMilliseconds;

        var response = context.Response;
        var statusCode = response.StatusCode;
        var contentType = response.ContentType;
        _logger.LogInformation(@"Completed: 
        {Method} {StatusCode} {ContentType} {Elapsed}", 
        method, statusCode, contentType, elapsed);
    }
}
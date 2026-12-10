using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.SuggestArrHome.Integration;

/// <summary>
/// Adds our script tag to the web client's index page without File Transformation. Same pattern other
/// plugins use: buffer the response, insert once (own marker), fix headers. On any problem the
/// original page is served untouched.
/// </summary>
public sealed class ScriptInjectionStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.UseMiddleware<ScriptInjectionMiddleware>();
            next(app);
        };
    }
}

public sealed class ScriptInjectionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ScriptInjectionMiddleware> _logger;

    public ScriptInjectionMiddleware(RequestDelegate next, ILogger<ScriptInjectionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!HtmlInjector.IsIndex(context.Request.Method, context.Request.Path.Value))
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        // Ask for an uncompressed, complete, unconditional response so the body can be edited.
        context.Request.Headers.Remove("Accept-Encoding");
        context.Request.Headers.Remove("Range");
        context.Request.Headers.Remove("If-None-Match");
        context.Request.Headers.Remove("If-Modified-Since");
        context.Request.Headers.Remove("If-Range");

        var original = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await _next(context).ConfigureAwait(false);
        }
        finally
        {
            context.Response.Body = original;
        }

        var bytes = buffer.ToArray();
        try
        {
            if (context.Response.StatusCode == StatusCodes.Status200OK
                && context.Response.ContentType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true
                && !context.Response.Headers.ContainsKey("Content-Encoding"))
            {
                var version = typeof(ScriptInjectionMiddleware).Assembly.GetName().Version?.ToString() ?? "0";
                var html = Encoding.UTF8.GetString(bytes);
                var injected = HtmlInjector.Inject(html, version);
                if (!ReferenceEquals(injected, html))
                {
                    bytes = Encoding.UTF8.GetBytes(injected);
                    context.Response.Headers.Remove("ETag");
                    context.Response.Headers.Remove("Last-Modified");
                    context.Response.Headers.CacheControl = "no-cache";
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Script injection failed; serving the original page");
        }

        context.Response.ContentLength = bytes.Length;
        await original.WriteAsync(bytes, context.RequestAborted).ConfigureAwait(false);
    }
}

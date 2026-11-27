using System.Net;
using LumaFlow.Security;

namespace LumaFlow.Web;

public static class ApiSecurity
{
    public static bool IsLocal(HttpContext context) => context.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip);

    public static IApplicationBuilder UseApiSecurity(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        context.Response.Headers["X-Frame-Options"] = "DENY";
        context.Response.Headers["Content-Security-Policy"] = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data: blob:; connect-src 'self'; frame-ancestors 'none'; base-uri 'self'";
        context.Response.Headers.CacheControl = "no-cache";

        var host = context.Request.Host.Host;
        var allowed = host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || host == "127.0.0.1" || host == "[::1]" ||
            host.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase) || host.Equals(DiscoveryService.Hostname, StringComparison.OrdinalIgnoreCase) || LocalNetwork.Current.Text.Contains(host);
        if (!allowed)
        {
            context.Response.StatusCode = 403;
            return;
        }
        var origin = context.Request.Headers.Origin.ToString();
        if (origin.Length > 0 && origin != $"{context.Request.Scheme}://{context.Request.Host}")
        {
            context.Response.StatusCode = 403;
            return;
        }

        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.Headers.CacheControl = "no-store";
            if (context.Request.Path == "/api/bootstrap")
            {
                if (!IsLocal(context))
                {
                    context.Response.StatusCode = 403;
                    return;
                }
            }
            else if (context.Request.Path != "/api/session")
            {
                var header = context.Request.Headers.Authorization.ToString();
                var pairing = context.RequestServices.GetRequiredService<PairingService>();
                if (!header.StartsWith("Bearer ", StringComparison.Ordinal) || !pairing.Authorize(header[7..], IsLocal(context)))
                {
                    context.Response.StatusCode = 401;
                    await context.Response.WriteAsJsonAsync(new
                    {
                        error = "Pair this browser using a fresh QR code on the PC."
                    });
                    return;
                }
            }
        }
        try
        {
            await next(context);
        }
        catch (ArgumentException ex) { context.Response.StatusCode = 400; await context.Response.WriteAsJsonAsync(new { error = ex.Message }); }
    });
}

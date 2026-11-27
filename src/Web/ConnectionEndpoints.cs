using LumaFlow.Configuration;
using LumaFlow.Security;
using QRCoder;

namespace LumaFlow.Web;

public static class ConnectionEndpoints
{
    public static void MapConnectionEndpoints(this WebApplication app)
    {
        app.MapGet("/api/bootstrap", (Settings settings) => new { token = settings.Token });
        app.MapPost("/api/session", (PairingClaim claim, PairingService pairing, AppOptions options) =>
            options.LanEnabled ? Results.Ok(pairing.Claim(claim)) : Results.BadRequest(new
            {
                error = "LAN access is disabled."
            })).RequireRateLimiting("pairing");
        app.MapGet("/api/network", (DiscoveryService discovery, AppOptions options) => new
        {
            urls = options.LanEnabled ? LocalNetwork.Current.Text.Select(ip => $"http://{ip}:{options.Port}/") : [],
            hostname = $"http://{DiscoveryService.Hostname}:{options.Port}/",
            discovery = discovery.Status,
            lanEnabled = options.LanEnabled
        });
        app.MapGet("/api/pair", (HttpContext context, PairingService pairing, AppOptions options) =>
        {
            if (!ApiSecurity.IsLocal(context))
                return Results.StatusCode(403);
            if (!options.LanEnabled)
                return Results.BadRequest(new
                {
                    error = "Phone access is disabled. Enable LAN access in setup."
                });
            var ticket = pairing.Ticket();
            var hostname = $"http://{DiscoveryService.Hostname}:{options.Port}/#token={ticket}";
            var urls = LocalNetwork.Current.Text.Select(ip => $"http://{ip}:{options.Port}/#token={ticket}").ToArray();
            using var qr = QRCodeGenerator.GenerateQrCode(hostname, QRCodeGenerator.ECCLevel.M);
            using var svg = new SvgQRCode(qr);
            return Results.Ok(new
            {
                urls,
                hostname,
                qr = svg.GetGraphic(5),
                expiresMinutes = 10
            });
        });
        app.MapGet("/api/paired-devices", (HttpContext context, PairingService pairing) => ApiSecurity.IsLocal(context) ? Results.Ok(pairing.Devices()) : Results.StatusCode(403));
        app.MapDelete("/api/paired-devices/{id}", (string id, HttpContext context, PairingService pairing) =>
        {
            if (!ApiSecurity.IsLocal(context))
                return Results.StatusCode(403);
            pairing.Revoke(id);
            return Results.Ok(new
            {
                ok = true
            });
        });
        app.MapPost("/api/shutdown", (HttpContext context, IHostApplicationLifetime lifetime) =>
        {
            if (!ApiSecurity.IsLocal(context))
                return Results.StatusCode(403);
            lifetime.StopApplication();
            return Results.Ok();
        });
    }
}

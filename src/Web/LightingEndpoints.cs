using LumaFlow.Effects;

namespace LumaFlow.Web;

public static class LightingEndpoints
{
    public static void MapLightingEndpoints(this WebApplication app)
    {
        app.MapPost("/api/lighting", async (Lighting value, LightingService rgb) => { await rgb.Apply(value); return Results.Ok(new { ok = true }); });
        app.MapPost("/api/rgb/leds", async (LedRequest request, LightingService rgb) => { await rgb.SetLedColors(request.DeviceId, request.Leds, request.Color); return Results.Ok(new { ok = true }); });
        app.MapPost("/api/rgb/identify", async (IdentifyRequest request, LightingService rgb) => { await rgb.Identify(request.DeviceId, request.Led); return Results.Ok(new { ok = true }); });
        app.MapPost("/api/rgb/layout", async (LayoutRequest request, LightingService rgb) => { await rgb.Configure(request.DeviceId, request.Counts); return Results.Ok(new { ok = true }); });
        app.MapGet("/api/studio", (LightingService rgb) => rgb.StudioState());
        app.MapGet("/api/studio/export", (LightingService rgb) => new StudioBundle(1, rgb.Layout, rgb.Scene));
        app.MapPost("/api/studio/mapping", async (LayoutConfig value, LightingService rgb) => { await rgb.SaveMapping(value); return Results.Ok(new { ok = true }); });
        app.MapPost("/api/studio/scene", async (StudioApply value, LightingService rgb) => { await rgb.ApplyStudio(value); return Results.Ok(new { ok = true }); });
        app.MapPost("/api/studio/preview", (StudioPreview value, LightingService rgb) => rgb.Preview(value));
    }
}

public record LedRequest(int DeviceId, int[] Leds, string? Color);
public record IdentifyRequest(int DeviceId, int Led);
public record LayoutRequest(int DeviceId, int[] Counts);

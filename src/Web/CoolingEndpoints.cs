namespace LumaFlow.Web;

public static class CoolingEndpoints
{
    public static void MapCoolingEndpoints(this WebApplication app)
    {
        app.MapPost("/api/fan", (FanRequest request, HardwareService hw, Settings settings) =>
        {
            var applied = hw.Apply(request.Id, request.Rule);
            lock (settings)
            {
                settings.FanPresets[request.Id] = applied;
                settings.Save();
            }
            return Results.Ok(new
            {
                ok = true
            });
        });
        app.MapPost("/api/fan/role", (FanRoleRequest request, HardwareService hw) =>
        {
            hw.SetRole(request.Id, request.Role);
            return Results.Ok(new
            {
                ok = true
            });
        });
        app.MapPost("/api/fan/feedback", (FanFeedbackRequest request, HardwareService hw) =>
        {
            hw.ConfirmFeedback(request.Id, request.Sensor);
            return Results.Ok(new
            {
                ok = true
            });
        });
        app.MapPost("/api/release", (HardwareService hw) => { hw.ReleaseAll(); return Results.Ok(new { ok = true }); });
    }
}

public record FanRequest(string Id, FanRule Rule);
public record FanRoleRequest(string Id, string Role);
public record FanFeedbackRequest(string Id, string Sensor);

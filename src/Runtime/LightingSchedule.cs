using LumaFlow.Effects;
namespace LumaFlow.Runtime;

public static class LightingSchedule
{
    public static TimeSpan Interval(Lighting lighting, SceneConfig scene, bool identifying)
    {
        if (!lighting.Enabled)
            return TimeSpan.FromSeconds(15);
        if (identifying)
            return TimeSpan.FromMilliseconds(50);
        if (lighting.Brightness == 0)
            return TimeSpan.FromSeconds(15);
        bool temperature = false;
        foreach (var layer in scene.Layers)
        {
            if (!layer.Enabled)
                continue;
            if (layer.Effect == "temperature")
            {
                temperature = true;
                continue;
            }
            if (layer.Effect is "audio" or "spectrum" or "screen" || layer.Effect != "static" && layer.Speed > 0)
                return TimeSpan.FromMilliseconds(50);
        }
        return TimeSpan.FromSeconds(temperature ? 1 : 15);
    }
}

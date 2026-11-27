// SPDX-License-Identifier: GPL-3.0-or-later
using System.Numerics;

namespace LumaFlow.Effects;

public record InputFrame(float Level, float[] Bands, float Beat, ScreenFrame? Screen, float? Temperature, float[]? BandChanges = null);
public sealed record ScreenFrame(int Width, int Height, Vector3[] Colors, DateTime Timestamp)
{
    public Vector3 Sample(float u, float v)
    {
        u = Math.Clamp(u, 0, 1) * (Width - 1);
        v = Math.Clamp(v, 0, 1) * (Height - 1);
        int x = (int)u, y = (int)v, x1 = Math.Min(x + 1, Width - 1), y1 = Math.Min(y + 1, Height - 1);
        float fx = u - x, fy = v - y;
        return Vector3.Lerp(Vector3.Lerp(Colors[y * Width + x], Colors[y * Width + x1], fx), Vector3.Lerp(Colors[y1 * Width + x], Colors[y1 * Width + x1], fx), fy);
    }
}
public static class EffectFields
{
    public static readonly EffectInfo[] Catalog = [
        new("static","Solid","A single color field."),new("rainbow","Spectrum","A moving rainbow across the mapped space."),new("wave","Color wave","A smooth blend between two colors."),new("breathing","Breathe","A gentle brightness pulse."),
        new("chase","Chase","Repeated moving dashes along a path or through the room."),new("comet","Comet","A bright head and fading trail."),new("scanner","Scanner","A light that sweeps forward and back."),new("sparkle","Sparkles","Deterministic twinkling points on any LED count."),new("fire","Fire","A moving field of heat and embers."),new("ripple","Ripples","Waves expanding from the canvas center."),
        new("temperature","Thermal","Green to red from current CPU/GPU heat.","temperature"),new("audio","Audio pulse","Responds to PC audio output level.","audio"),new("spectrum","Audio spectrum","Maps logarithmic frequency bands across the layout.","audio"),new("screen","Screen ambience","Each LED samples the screen at its mapped position.","screen") ];
    public static bool Needs(SceneConfig scene, string input) => scene.Layers.Any(l => l.Enabled && Catalog.Any(e => e.Id == l.Effect && e.Input == input));
    public static Vector3 Hex(string s) => new(Convert.ToInt32(s[1..3], 16) / 255f, Convert.ToInt32(s[3..5], 16) / 255f, Convert.ToInt32(s[5..7], 16) / 255f);
    public static float Fract(float f) => f - MathF.Floor(f);
    private static float Hash(float n) => Fract(MathF.Sin(n * 127.1f + 311.7f) * 43758.5453f);
    private static float Noise(float x, float y, float t)
    {
        float i = MathF.Floor(x), j = MathF.Floor(y), f = Fract(x), g = Fract(y);
        f = f * f * (3 - 2 * f);
        g = g * g * (3 - 2 * g);
        float A(float a, float b) => Hash(a * 17 + b * 113 + MathF.Floor(t));
        float n0 = float.Lerp(float.Lerp(A(i, j), A(i + 1, j), f), float.Lerp(A(i, j + 1), A(i + 1, j + 1), f), g);
        float n1 = float.Lerp(float.Lerp(Hash(i * 17 + j * 113 + MathF.Floor(t) + 1), Hash((i + 1) * 17 + j * 113 + MathF.Floor(t) + 1), f), float.Lerp(Hash(i * 17 + (j + 1) * 113 + MathF.Floor(t) + 1), Hash((i + 1) * 17 + (j + 1) * 113 + MathF.Floor(t) + 1), f), g);
        return float.Lerp(n0, n1, Fract(t));
    }
    public static Vector3 Hue(float h)
    {
        h = Fract(h) * 6;
        float x = 1 - Math.Abs(h % 2 - 1);
        return h switch
        {
            < 1 => new(1, x, 0),
            < 2 => new(x, 1, 0),
            < 3 => new(0, 1, x),
            < 4 => new(0, x, 1),
            < 5 => new(x, 0, 1),
            _ => new(1, 0, x)
        };
    }
    public readonly record struct LayerConstants(EffectLayer Layer, Vector3 Color, Vector3 Color2, float Cos, float Sin);
    public readonly record struct PreparedSample(LayerConstants Constants, LedPoint Point, float Coordinate, float Seed, float AudioSpan = 0);
    public static LayerConstants Compile(EffectLayer l)
    {
        float a = l.Direction * MathF.PI / 180;
        return new(l, Hex(l.Color), Hex(l.Color2), MathF.Cos(a), MathF.Sin(a));
    }
    public static PreparedSample Prepare(LayerConstants c, LedPoint p)
    {
        var l = c.Layer;
        float coordinate = l.Space switch
        {
            "path" => p.Path,
            "radial" => Vector2.Distance(new(p.X, p.Y), new(.5f, .5f)) * 1.41421356f,
            _ => (p.X - .5f) * c.Cos + (p.Y - .5f) * c.Sin + .5f
        };
        return new(c, p, coordinate * l.Scale, l.Effect == "sparkle" ? Seed(p) : 0);
    }
    public static Vector3 Sample(EffectLayer l, LedPoint p, double seconds, InputFrame input) => Sample(Prepare(Compile(l), p), seconds, input);
    public static Vector3 Sample(PreparedSample prepared, double seconds, InputFrame input)
    {
        var l = prepared.Constants.Layer;
        var p = prepared.Point;
        float time = (float)(seconds % 100000) * l.Speed;
        float coordinate = prepared.Coordinate;
        var c1 = prepared.Constants.Color;
        var c2 = prepared.Constants.Color2;
        float phase = Fract(coordinate - time * .2f), width = Math.Max(.005f, l.Width);
        switch (l.Effect)
        {
            case "static":
                return c1;
            case "rainbow":
                return Hue(coordinate + time * .1f);
            case "wave":
                return Vector3.Lerp(c1, c2, .5f + .5f * MathF.Sin((coordinate - time * .15f) * 2 * MathF.PI));
            case "breathing":
                return c1 * (.04f + .96f * (.5f + .5f * MathF.Sin(time * 2)));
            case "chase":
                return c1 * (phase < width ? 1 : 0);
            case "comet":
                return c1 * MathF.Pow(Math.Clamp(1 - phase / width, 0, 1), 2);
            case "scanner":
                return c1 * Math.Clamp(1 - Math.Abs(Fract(coordinate) - Math.Abs(Fract(time * .15f) * 2 - 1)) / width, 0, 1);
            case "sparkle":
                float seed = prepared.Seed, epoch = MathF.Floor(time * 2 + seed), gate = Hash(epoch + seed * 431) < l.Density ? 1 : 0;
                return Vector3.Lerp(c1, c2, Hash(seed + epoch + 1)) * gate * MathF.Pow(MathF.Sin(Fract(time * 2 + seed) * MathF.PI), 4);
            case "fire":
                float heat = Math.Clamp(Noise(p.X * l.Scale * 6, p.Y * l.Scale * 4 - time * .3f, time * 2) * 1.3f + (1 - p.Y) * .25f - .25f, 0, 1);
                return heat < .5f ? Vector3.Lerp(Vector3.Zero, c1, heat * 2) : Vector3.Lerp(c1, c2, (heat - .5f) * 2);
            case "ripple":
                float distance = Vector2.Distance(new(p.X, p.Y), new(.5f, .5f)) * l.Scale;
                float wave = Fract(distance - time * .2f);
                return Vector3.Lerp(c1, c2, Math.Clamp(distance, 0, 1)) * MathF.Pow(Math.Clamp(1 - wave / width, 0, 1), 2);
            case "temperature":
                return input.Temperature is { } temp ? Hue((1 - Math.Clamp((temp - 35) / 50, 0, 1)) / 3) : new(.25f, .25f, .25f);
            case "audio":
                return Vector3.Lerp(c1, c2, Math.Clamp(input.Beat * l.AudioGain, 0, 1)) * Math.Clamp(input.Level * 3 * l.AudioGain, 0, 1);
            case "spectrum":
                if (input.Bands.Length == 0)
                    return Vector3.Zero;
                int band = Math.Clamp((int)(Fract(coordinate * .99999f) * input.Bands.Length), 0, input.Bands.Length - 1);
                float bandLevel = input.Bands[band] * FrequencyGain(l, band, input.Bands.Length), bandChange = input.BandChanges is { } changes && band < changes.Length ? changes[band] * FrequencyGain(l, band, input.Bands.Length) : 0;
                if (l.AudioResponse != "level")
                {
                    int dominantBand = band;
                    float strongest = FrequencyResponse(l.AudioResponse, bandLevel, bandChange);
                    float center = Fract(coordinate * .99999f);
                    int first = Math.Clamp((int)MathF.Floor((center - prepared.AudioSpan / 2) * input.Bands.Length), 0, input.Bands.Length - 1);
                    int last = Math.Clamp((int)MathF.Ceiling((center + prepared.AudioSpan / 2) * input.Bands.Length), first + 1, input.Bands.Length);
                    for (int i = first; i < last; i++)
                    {
                        float localLevel = input.Bands[i] * FrequencyGain(l, i, input.Bands.Length);
                        float localChange = input.BandChanges is { } delta && i < delta.Length ? delta[i] * FrequencyGain(l, i, input.Bands.Length) : 0;
                        float strength = FrequencyResponse(l.AudioResponse, localLevel, localChange);
                        if (strength > strongest)
                        {
                            strongest = strength;
                            dominantBand = i;
                        }
                        bandLevel = Math.Max(bandLevel, localLevel);
                        bandChange = Math.Max(bandChange, localChange);
                    }
                    band = dominantBand;
                }
                float response = FrequencyResponse(l.AudioResponse, bandLevel, bandChange);
                return Vector3.Lerp(c1, c2, (float)band / Math.Max(1, input.Bands.Length - 1)) * Math.Clamp(response * 3 * l.AudioGain, 0, 1);
            case "screen":
                return input.Screen is { } s && DateTime.UtcNow - s.Timestamp < TimeSpan.FromSeconds(2) ? s.Sample(p.X, p.Y) : Vector3.Zero;
            default:
                return Vector3.Zero;
        }
    }
    private static float FrequencyGain(EffectLayer layer, int band, int count) => band < count / 3 ? layer.BassGain : band < count * 2 / 3 ? layer.MidGain : layer.TrebleGain;
    private static float FrequencyResponse(string mode, float level, float change) => mode switch { "changes" => change, "hybrid" => level * .55f + change * .8f, _ => level };
    private static float Seed(LedPoint p)
    {
        uint hash = 2166136261;
        foreach (char c in p.DeviceKey)
        {
            hash ^= c;
            hash *= 16777619;
        }
        return (hash % 10000 + p.Led * 37) % 10000 / 10000f;
    }
    public static Vector3 Blend(Vector3 under, Vector3 over, float opacity, string mode)
    {
        float t = Math.Clamp(opacity / 100, 0, 1);
        return Vector3.Clamp(mode switch
        {
            "add" => under + over * t,
            "screen" => Vector3.One - (Vector3.One - under) * (Vector3.One - over * t),
            "multiply" => under * Vector3.Lerp(Vector3.One, over, t),
            "max" => Vector3.Max(under, over * t),
            _ => Vector3.Lerp(under, over, t)
        }, Vector3.Zero, Vector3.One);
    }
    public static uint Pack(Vector3 c, float brightness, float gamma = 1)
    {
        c = Vector3.Clamp(c, Vector3.Zero, Vector3.One);
        float b = Math.Clamp(brightness / 100, 0, 1);
        return (uint)((byte)(MathF.Pow(c.X, gamma) * b * 255) | ((byte)(MathF.Pow(c.Y, gamma) * b * 255) << 8) | ((byte)(MathF.Pow(c.Z, gamma) * b * 255) << 16));
    }
    public static Dictionary<string, uint[]> Render(SceneConfig scene, LedPoint[] points, LumaFlow.NativeRgb.RgbDevice[] devices, double time, InputFrame input, float brightness)
    {
        return new SceneRenderer(scene, points, devices).Render(time, input, brightness);
    }
    public static SceneConfig Legacy(Lighting value) => new(value.Effect, [new("legacy", value.Effect, value.Color, Space: value.Effect is "rainbow" or "wave" ? "layout" : "path")], Smoothing: 0);
    public static readonly ScenePreset[] Presets = [
        new("spectrum","Spectrum sweep",new("Spectrum sweep",[new("spectrum","rainbow")])),
        new("chase","Path chase",new("Path chase",[new("trail","chase",Space:"path",Width:.15f)])),
        new("comets","Orbiting comets",new("Orbiting comets",[new("base","static",Opacity:10),new("comet","comet",Color:"#ffffff",Blend:"add",Space:"path",Width:.4f)])),
        new("waves","Room waves",new("Room waves",[new("wave","wave",Scale:1.5f)])),
        new("sparkles","Starlight",new("Starlight",[new("night","static",Color:"#101830"),new("stars","sparkle",Color:"#ffffff",Color2:"#a99aff",Blend:"add",Density:.35f)])),
        new("fire","Ember field",new("Ember field",[new("flame","fire",Color:"#e92b04",Color2:"#ffe28b")])),
        new("ripple","Ripples",new("Ripples",[new("ripples","ripple",Width:.35f)])),
        new("scanner","Scanner",new("Scanner",[new("scan","scanner",Color:"#ff3155",Space:"path",Width:.2f)])),
        new("audio","Audio spectrum",new("Audio spectrum",[new("music","spectrum",Color:"#49d5d1",Color2:"#f166d6")])),
        new("music-flow","Music flow",new("Music flow",[
            new("frequencies","spectrum",Color:"#0068ff",Color2:"#00dfc4",Space:"path",AudioGain:2,AudioResponse:"hybrid"),
            new("beat-accent","audio",Color:"#0068ff",Color2:"#49e9db",Opacity:15,Blend:"add",AudioGain:1.5f)
        ],Smoothing:70)),
        new("screen","Screen ambience",new("Screen ambience",[new("screen","screen")],Smoothing:180)),
        new("screen-stars","Screen + stars",new("Screen + stars",[new("screen","screen"),new("stars","sparkle",Color:"#ffffff",Opacity:25,Blend:"add",Density:.2f)],Smoothing:150)),
        new("thermal","Thermal wave",new("Thermal wave",[new("heat","temperature"),new("wave","wave",Opacity:20,Blend:"screen",Space:"path")]))];
}

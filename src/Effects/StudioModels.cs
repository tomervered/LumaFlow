// SPDX-License-Identifier: GPL-3.0-or-later
using LumaFlow.NativeRgb;

namespace LumaFlow.Effects;

public record MapGroup(string Id, string Name, string DeviceKey, int Zone = 0, int Start = 0, int Count = 0, string Shape = "line", float X = .5f, float Y = .5f, float Width = .7f, float Height = .2f, float Rotation = 0, bool Reverse = false, int Columns = 8, bool Serpentine = true);
public record LayoutConfig(MapGroup[] Groups);
public record LedPoint(string DeviceKey, int Led, int Zone, string GroupId, float X, float Y, float Path);
public record EffectLayer(string Id, string Effect = "rainbow", string Color = "#a99aff", string Color2 = "#66d9c5", float Opacity = 100, string Blend = "replace", string Space = "layout", string? GroupId = null, float Speed = 1, float Scale = 1, float Direction = 0, float Width = .15f, float Density = .4f, bool Enabled = true, float AudioGain = 1, string AudioResponse = "level", float BassGain = 1, float MidGain = 1, float TrebleGain = 1);
public record CaptureRegion(float X = 0, float Y = 0, float Width = 1, float Height = 1);
public record SceneConfig(string Name, EffectLayer[] Layers, float Smoothing = 120, float Gamma = 1, int Monitor = 0, CaptureRegion? Region = null, bool HonorOverrides = true);
public record EffectInfo(string Id, string Name, string Description, string Input = "time");
public record ScenePreset(string Id, string Name, SceneConfig Scene);
/// <summary>Layout is optional; when present the mapping and scene are validated and committed together.</summary>
public record StudioApply(SceneConfig Scene, bool Enabled = true, float Brightness = 60, float Speed = 40, LayoutConfig? Layout = null);
public record StudioPreview(SceneConfig Scene, LayoutConfig Layout, double Time = 0, bool Compact = false);
public record StudioBundle(int Version, LayoutConfig Layout, SceneConfig Scene);

public static class StudioRules
{
    public static void Validate(LayoutConfig value)
    {
        if (value?.Groups is null || value.Groups.Length > 128)
            throw new ArgumentException("A layout supports up to 128 mapping pieces.");
        if (value.Groups.Select(g => g?.Id).Distinct().Count() != value.Groups.Length)
            throw new ArgumentException("Mapping piece IDs must be unique.");
        foreach (var g in value.Groups)
        {
            if (g is null || string.IsNullOrWhiteSpace(g.Id) || g.Id.Length > 96 || string.IsNullOrWhiteSpace(g.DeviceKey) || g.DeviceKey.Length > 128 || string.IsNullOrWhiteSpace(g.Name) || g.Name.Length > 80)
                throw new ArgumentException("Each mapping piece needs a valid ID, name, and device.");
            if (g.Shape is not ("line" or "ring" or "fan" or "grid" or "point") || g.Zone < 0 || g.Zone > 1024 || g.Start < 0 || g.Start > 100000 || g.Count < 0 || g.Count > 100000 || g.Columns < 1 || g.Columns > 1000)
                throw new ArgumentException("Invalid mapping shape or LED range. Count 0 means all remaining LEDs in the zone.");
            if (!Unit(g.X) || !Unit(g.Y) || !float.IsFinite(g.Width) || !float.IsFinite(g.Height) || g.Width is < 0 or > 2 || g.Height is < 0 or > 2 || !float.IsFinite(g.Rotation) || Math.Abs(g.Rotation) > 3600)
                throw new ArgumentException("Mapping coordinates must be finite; positions use 0–100% of the canvas.");
        }
    }
    public static void Validate(SceneConfig value)
    {
        if (value is null || string.IsNullOrWhiteSpace(value.Name) || value.Name.Length > 80 || value.Layers is null || value.Layers.Length < 1 || value.Layers.Length > 12 || value.Layers.Select(l => l?.Id).Distinct().Count() != value.Layers.Length)
            throw new ArgumentException("Name the scene and use 1–12 layers with unique IDs.");
        if (!float.IsFinite(value.Smoothing) || value.Smoothing is < 0 or > 2000 || !float.IsFinite(value.Gamma) || value.Gamma is < .5f or > 3 || value.Monitor < 0 || value.Monitor > 31)
            throw new ArgumentException("Invalid smoothing, gamma, or monitor selection.");
        var r = value.Region ?? new();
        if (!Unit(r.X) || !Unit(r.Y) || !float.IsFinite(r.Width) || !float.IsFinite(r.Height) || r.Width is <= 0 or > 1 || r.Height is <= 0 or > 1 || r.X + r.Width > 1.0001f || r.Y + r.Height > 1.0001f)
            throw new ArgumentException("Screen capture region must stay inside the selected display.");
        foreach (var l in value.Layers)
        {
            if (l is null || string.IsNullOrWhiteSpace(l.Id) || l.Id.Length > 96 || !EffectFields.Catalog.Any(e => e.Id == l.Effect) || !Hex(l.Color) || !Hex(l.Color2))
                throw new ArgumentException("Unknown effect or invalid layer color.");
            if (l.Blend is not ("replace" or "add" or "screen" or "multiply" or "max") || l.Space is not ("layout" or "path" or "radial") || l.GroupId?.Length > 96)
                throw new ArgumentException("Invalid blending, coordinate space, or group selection.");
            if (l.AudioResponse is not ("level" or "changes" or "hybrid") || new[] { l.BassGain, l.MidGain, l.TrebleGain }.Any(g => !float.IsFinite(g) || g is < 0 or > 8))
                throw new ArgumentException("Choose a valid frequency response and band gains between 0 and 8.");
            if (!float.IsFinite(l.AudioGain) || l.AudioGain is < .1f or > 8)
                throw new ArgumentException("Audio sensitivity must be between 0.1 and 8.");
            if (!float.IsFinite(l.Opacity) || l.Opacity is < 0 or > 100 || !float.IsFinite(l.Speed) || l.Speed is < 0 or > 8 || !float.IsFinite(l.Scale) || l.Scale is < .1f or > 20 || !float.IsFinite(l.Direction) || Math.Abs(l.Direction) > 3600 || !float.IsFinite(l.Width) || l.Width is < .005f or > 1 || !Unit(l.Density))
                throw new ArgumentException("Layer controls are outside their allowed ranges.");
        }
    }
    public static bool Unit(float v) => float.IsFinite(v) && v >= 0 && v <= 1;
    private static bool Hex(string? s) => s is not null && System.Text.RegularExpressions.Regex.IsMatch(s, "^#[0-9a-fA-F]{6}$");
}

public static class LedMapping
{
    public static MapGroup[] Groups(LayoutConfig layout, RgbDevice[] devices)
    {
        var result = layout.Groups.ToList();
        int total = Math.Max(1, devices.Sum(d => d.ZoneDetails.Length)), row = 0;
        foreach (var d in devices)
            foreach (var z in d.ZoneDetails)
            {
                if (!result.Any(g => g.DeviceKey == d.Key && g.Zone == z.Index))
                    result.Add(new($"{d.Key}-z{z.Index}", d.Name + " · " + z.Name, d.Key, z.Index, X: .5f, Y: (row + .5f) / total, Width: .72f, Height: Math.Min(.2f, .7f / total)));
                row++;
            }
        return result.ToArray();
    }
    public static LedPoint[] Resolve(LayoutConfig layout, RgbDevice[] devices)
    {
        var groups = Groups(layout, devices);
        var points = new List<LedPoint>();
        foreach (var d in devices)
            foreach (var z in d.ZoneDetails)
            {
                var zoneGroups = groups.Where(g => g.DeviceKey == d.Key && g.Zone == z.Index).ToArray();
                var assigned = new HashSet<int>();
                foreach (var g in zoneGroups)
                {
                    int count = Math.Max(0, Math.Min(g.Count == 0 ? z.Count - g.Start : g.Count, z.Count - g.Start));
                    for (int i = 0; i < count; i++)
                        if (assigned.Add(g.Start + i))
                        {
                            var (x, y, path) = Position(g, i, count);
                            points.Add(new(d.Key, z.Offset + g.Start + i, z.Index, g.Id, x, y, path));
                        }
                }
                for (int i = 0; i < z.Count; i++)
                    if (!assigned.Contains(i))
                        points.Add(new(d.Key, z.Offset + i, z.Index, $"unmapped-{d.Key}-z{z.Index}", z.Count <= 1 ? .5f : .1f + .8f * i / (z.Count - 1), .5f, z.Count <= 1 ? .5f : (float)i / (z.Count - 1)));
            }
        return points.OrderBy(p => p.DeviceKey, StringComparer.Ordinal).ThenBy(p => p.Led).ToArray();
    }
    public static (float X, float Y, float Path) Position(MapGroup g, int index, int count)
    {
        int i = g.Reverse ? count - 1 - index : index;
        float t = count <= 1 ? .5f : (float)i / (g.Shape is "ring" or "fan" ? count : count - 1);
        float x = 0, y = 0;
        switch (g.Shape)
        {
            case "fan":
            case "ring":
                x = MathF.Cos(t * 2 * MathF.PI - MathF.PI / 2) * g.Width / 2;
                y = MathF.Sin(t * 2 * MathF.PI - MathF.PI / 2) * g.Width / 2;
                break;
            case "line":
                x = (t - .5f) * g.Width;
                break;
            case "grid":
                int columns = Math.Max(1, Math.Min(g.Columns, count)), rows = Math.Max(1, (count + columns - 1) / columns), row = i / columns, col = i % columns;
                if (g.Serpentine && row % 2 == 1)
                    col = columns - 1 - col;
                x = columns <= 1 ? 0 : ((float)col / (columns - 1) - .5f) * g.Width;
                y = rows <= 1 ? 0 : ((float)row / (rows - 1) - .5f) * g.Height;
                break;
        }
        float a = g.Rotation * MathF.PI / 180, rx = x * MathF.Cos(a) - y * MathF.Sin(a), ry = x * MathF.Sin(a) + y * MathF.Cos(a);
        return (Math.Clamp(g.X + rx, 0, 1), Math.Clamp(g.Y + ry, 0, 1), t);
    }
    public static void CheckOverlap(LayoutConfig layout, RgbDevice[] devices)
    {
        foreach (var d in devices)
            foreach (var z in d.ZoneDetails)
            {
                var used = new HashSet<int>();
                foreach (var g in layout.Groups.Where(g => g.DeviceKey == d.Key && g.Zone == z.Index))
                {
                    int n = Math.Max(0, Math.Min(g.Count == 0 ? z.Count - g.Start : g.Count, z.Count - g.Start));
                    for (int i = 0; i < n; i++)
                        if (!used.Add(g.Start + i))
                            throw new ArgumentException("Mapping pieces overlap on " + d.Name + " / " + z.Name + ". Give each LED one position.");
                }
            }
    }
}

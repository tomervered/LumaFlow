// SPDX-License-Identifier: GPL-2.0-or-later
using System.Drawing;
namespace LumaFlow.NativeRgb;

public static class LedFrame
{
    public static Dictionary<int, string> RemapOverrides(RgbZone[] before, RgbZone[] after, IReadOnlyDictionary<int, string>? values)
    {
        var result = new Dictionary<int, string>();
        if (values is null)
            return result;
        foreach (var oldZone in before)
        {
            var next = after.FirstOrDefault(z => z.Index == oldZone.Index);
            if (next is null)
                continue;
            foreach (var (index, color) in values)
            {
                int local = index - oldZone.Offset;
                if (local >= 0 && local < Math.Min(oldZone.Count, next.Count))
                    result[next.Offset + local] = color;
            }
        }
        return result;
    }
    public static bool RequiresWrite(bool force, uint[]? previous, uint[] current) => force || previous is null || !current.AsSpan().SequenceEqual(previous);
    public static uint[] ApplyOverrides(uint[] scene, IReadOnlyDictionary<int, string>? overrides, float brightness)
    {
        var packed = overrides?.ToDictionary(k => k.Key, k => ParseColor(k.Value));
        return ApplyPackedOverrides(scene, packed, brightness);
    }
    public static uint ParseColor(string hex)
    {
        var c = ColorTranslator.FromHtml(hex);
        return (uint)(c.R | (c.G << 8) | (c.B << 16));
    }
    public static uint[] ApplyPackedOverrides(uint[] scene, IReadOnlyDictionary<int, uint>? overrides, float brightness)
    {
        var result = scene.ToArray();
        ApplyPackedOverridesInPlace(result, overrides, brightness);
        return result;
    }
    public static void ApplyPackedOverridesInPlace(Span<uint> result, IReadOnlyDictionary<int, uint>? overrides, float brightness)
    {
        if (overrides is null || overrides.Count == 0)
            return;
        float scale = Math.Clamp(brightness, 0, 100) / 100;
        foreach (var (index, c) in overrides)
            if (index >= 0 && index < result.Length)
                result[index] = (uint)((byte)((c & 255) * scale) | ((byte)(((c >> 8) & 255) * scale) << 8) | ((byte)(((c >> 16) & 255) * scale) << 16));
    }
}

// SPDX-License-Identifier: GPL-3.0-or-later
using System.Numerics;
using LumaFlow.NativeRgb;
namespace LumaFlow.Effects;

/// <summary>Compile invariant colors, projection, masks and destinations once per scene/layout.
/// Render returns borrowed buffers, valid until the next render on this instance.</summary>
public sealed class SceneRenderer
{
    private sealed record Pixel(uint[] Output, int Index, EffectFields.PreparedSample[] Samples);
    private readonly Dictionary<string, uint[]> buffers;
    private readonly Pixel[] pixels;
    private readonly float gamma;
    public SceneRenderer(SceneConfig scene, LedPoint[] points, RgbDevice[] devices)
    {
        gamma = scene.Gamma;
        buffers = devices.ToDictionary(d => d.Key, d => new uint[d.Leds]);
        var layers = scene.Layers.Where(l => l.Enabled).Select(EffectFields.Compile).ToArray();
        var groupSizes = points.GroupBy(p => p.GroupId).ToDictionary(g => g.Key, g => g.Count());
        pixels = points.Where(p => buffers.ContainsKey(p.DeviceKey) && p.Led >= 0 && p.Led < buffers[p.DeviceKey].Length).Select(p => new Pixel(buffers[p.DeviceKey], p.Led, layers.Where(l => string.IsNullOrEmpty(l.Layer.GroupId) || l.Layer.GroupId == p.GroupId).Select(l => EffectFields.Prepare(l, p) with { AudioSpan = groupSizes[p.GroupId] <= 1 ? 1 : 1f / (groupSizes[p.GroupId] - 1) }).ToArray())).ToArray();
    }
    public Dictionary<string, uint[]> Render(double time, InputFrame input, float brightness)
    {
        foreach (var pixel in pixels)
        {
            var color = Vector3.Zero;
            foreach (var sample in pixel.Samples)
            {
                var l = sample.Constants.Layer;
                color = EffectFields.Blend(color, EffectFields.Sample(sample, time, input), l.Opacity, l.Blend);
            }
            pixel.Output[pixel.Index] = EffectFields.Pack(color, brightness, gamma);
        }
        return buffers;
    }
}

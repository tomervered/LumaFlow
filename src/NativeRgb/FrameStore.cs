namespace LumaFlow.NativeRgb;

/// <summary>Reuses published buffers; readers never observe a renderer mutating a borrowed array.</summary>
public sealed class FrameStore
{
    private readonly object gate = new();
    private readonly Dictionary<string, uint[]> frames = new();
    public bool NeedsWrite(string key, uint[] colors, bool force)
    {
        lock (gate)
            return LedFrame.RequiresWrite(force, frames.GetValueOrDefault(key), colors);
    }
    public void Publish(string key, uint[] colors)
    {
        lock (gate)
        {
            if (!frames.TryGetValue(key, out var target) || target.Length != colors.Length)
                frames[key] = target = new uint[colors.Length];
            colors.CopyTo(target, 0);
        }
    }
    public Dictionary<string, uint[]> Snapshot()
    {
        lock (gate)
            return frames.ToDictionary(p => p.Key, p => p.Value.ToArray());
    }
    public Dictionary<string, string[]> HexSnapshot()
    {
        lock (gate)
            return frames.ToDictionary(p => p.Key, p => p.Value.Select(c => $"#{c & 255:x2}{(c >> 8) & 255:x2}{(c >> 16) & 255:x2}").ToArray());
    }
    public void Clear()
    {
        lock (gate)
            frames.Clear();
    }
}

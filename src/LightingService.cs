using System.Diagnostics;
using HidSharp;
using LumaFlow.Runtime;
using System.Numerics;
using LumaFlow.NativeRgb;
using LumaFlow.Effects;

namespace LumaFlow;

public sealed class LightingService(Settings settings, HardwareService hardware) : BackgroundService
{
    private readonly NativeRgbEngine rgb = new(settings);
    private readonly SemaphoreSlim gate = new(1);
    private Lighting current = settings.Lighting with { Enabled = false };
    private SceneConfig scene = settings.Scene;
    private LayoutConfig layout = settings.Layout;
    private RgbDevice[] deviceSnapshot = [];
    private LedPoint[] points = [];
    private AudioInputs? audio;
    private ScreenInputs? screen;
    private InputFrame inputs = new(0, [], 0, null, null);
    private bool modeSet;
    private SceneRenderer? renderPlan;
    private SceneConfig? renderScene;
    private RgbDevice[] renderDevices = [];
    private readonly object previewGate = new();
    private (SceneConfig Scene, LayoutConfig Layout, RgbDevice[] Devices, LedPoint[] Points, SceneRenderer Renderer)? previewCache;
    private readonly FrameStore frames = new();
    private readonly SemaphoreSlim changed = new(0, 1);
    private readonly Dictionary<string, uint[]> outputBuffers = [];
    private int topologyDirty;
    private void Wake()
    {
        try
        {
            changed.Release();
        }
        catch (SemaphoreFullException) { }
    }
    private readonly Dictionary<string, Dictionary<int, uint>> overrideColors = [];
    private readonly Dictionary<string, uint[]> baseFrames = [];
    private readonly Dictionary<string, Vector3[]> smoothed = [];
    private (string Key, int Led, DateTime Until)? identify;
    public string Status { get; private set; } = "Discovering native USB RGB controllers";
    public string CaptureStatus { get; private set; } = "Idle";
    public float OutputFps
    {
        get; private set;
    }
    public Lighting Current => current;
    public RgbDevice[] Devices => deviceSnapshot;
    public bool Connected => deviceSnapshot.Length > 0;
    public string[] Errors => rgb.Errors;
    public Dictionary<string, string[]> Frames => frames.HexSnapshot();
    public Dictionary<string, uint[]> FrameSnapshot() => frames.Snapshot();
    public SceneConfig Scene => scene;
    public InputFrame InputSnapshot => inputs;
    public LayoutConfig Layout => layout;
    public Dictionary<string, Dictionary<int, string>> Overrides
    {
        get
        {
            lock (settings)
                return settings.LedOverrides.ToDictionary(kv => kv.Key, kv => new Dictionary<int, string>(kv.Value));
        }
    }
    public object StudioState() => new { scene, layout = new LayoutConfig(LedMapping.Groups(layout, deviceSnapshot)), points = LedMapping.Resolve(layout, deviceSnapshot), effects = EffectFields.Catalog, presets = EffectFields.Presets, fps = OutputFps, capture = CaptureStatus, input = new { level = inputs.Level, bands = inputs.Bands, changes = inputs.BandChanges, beat = inputs.Beat, screenReady = inputs.Screen is not null }, monitors = System.Windows.Forms.Screen.AllScreens.Select((s, i) => new { id = i, name = $"Display {i + 1}", width = s.Bounds.Width, height = s.Bounds.Height, primary = s.Primary }) };
    public object Preview(StudioPreview value)
    {
        if (value is null)
            throw new ArgumentException("Provide a scene and layout.");
        if (!double.IsFinite(value.Time) || value.Time < 0 || value.Time > 1e9)
            throw new ArgumentException("Invalid preview time.");
        lock (previewGate)
        {
            if (value?.Scene?.Layers is null || value.Layout?.Groups is null)
                throw new ArgumentException("Provide a scene and layout.");
            var devices = deviceSnapshot;
            var cache = previewCache;
            bool same = cache is { } c && ReferenceEquals(c.Devices, devices) && c.Scene with
            {
                Layers = value.Scene.Layers
            } == value.Scene && c.Scene.Layers.SequenceEqual(value.Scene.Layers) && c.Layout.Groups.SequenceEqual(value.Layout.Groups);
            if (!same)
            {
                StudioRules.Validate(value.Scene);
                StudioRules.Validate(value.Layout);
                LedMapping.CheckOverlap(value.Layout, devices);
                var mapped = LedMapping.Resolve(value.Layout, devices);
                cache = (value.Scene, value.Layout, devices, mapped, new SceneRenderer(value.Scene, mapped, devices));
                previewCache = cache;
            }
            var entry = cache!.Value;
            var rendered = entry.Renderer.Render(value.Time, inputs, 100);
            if (value.Scene.HonorOverrides)
                lock (settings)
                {
                    if (settings.LedOverrides.Values.Any(v => v.Count > 0))
                        rendered = rendered.ToDictionary(p => p.Key, p => settings.LedOverrides.TryGetValue(p.Key, out var saved) && saved.Count > 0 ? LedFrame.ApplyOverrides(p.Value, saved, 100) : p.Value);
                }
            var readiness = new
            {
                audioReady = audio is not null,
                screenReady = inputs.Screen is not null
            };
            if (value.Compact)
                return new
                {
                    colors = entry.Points.Select(p => Hex(rendered[p.DeviceKey][p.Led])).ToArray(),
                    input = readiness,
                    previewOnly = true
                };
            return new
            {
                points = entry.Points.Select(point => new { point.DeviceKey, point.Led, point.Zone, point.GroupId, point.X, point.Y, point.Path, color = Hex(rendered[point.DeviceKey][point.Led]) }).ToArray(),
                input = readiness,
                previewOnly = true
            };
        }
    }
    public async Task SaveMapping(LayoutConfig value)
    {
        StudioRules.Validate(value);
        await gate.WaitAsync();
        try
        {
            LedMapping.CheckOverlap(value, deviceSnapshot);
            layout = value with
            {
                Groups = value.Groups.ToArray()
            };
            points = LedMapping.Resolve(layout, deviceSnapshot);
            renderPlan = null;
            smoothed.Clear();
            lock (settings)
            {
                settings.Layout = layout;
                settings.Save();
            }
        }
        finally { gate.Release(); Wake(); }
    }
    public Task ApplyStudio(StudioApply value) => ApplyStudio(value, keepTargets: true, targetKeys: null);

    /// <summary>
    /// Validates the scene, optional mapping and targets, then commits them in one gated step.
    /// A failure leaves the previous live lighting, mapping and selection untouched (no pause-then-fail).
    /// </summary>
    /// <param name="keepTargets">True keeps the current output targets; false uses <paramref name="targetKeys"/> (null = all devices).</param>
    public async Task ApplyStudio(StudioApply value, bool keepTargets, string[]? targetKeys)
    {
        if (value?.Scene is null)
            throw new ArgumentException("Provide a scene.");
        StudioRules.Validate(value.Scene);
        if (value.Layout is not null)
            StudioRules.Validate(value.Layout);
        await gate.WaitAsync();
        try
        {
            var lighting = current with
            {
                Effect = "studio",
                Enabled = value.Enabled,
                Brightness = value.Brightness,
                Speed = value.Speed,
                Devices = keepTargets ? current.Devices : targetKeys is null ? null : deviceSnapshot.Where(d => targetKeys.Contains(d.Key)).Select(d => d.Id).ToArray()
            };
            ValidateLighting(lighting);
            LayoutConfig? nextLayout = null;
            if (value.Layout is not null)
            {
                LedMapping.CheckOverlap(value.Layout, deviceSnapshot);
                nextLayout = value.Layout with
                {
                    Groups = value.Layout.Groups.ToArray()
                };
            }
            await SetLighting(lighting, value.Scene);
            if (nextLayout is not null)
            {
                layout = nextLayout;
                points = LedMapping.Resolve(layout, deviceSnapshot);
                renderPlan = null;
                smoothed.Clear();
            }
            scene = value.Scene with
            {
                Layers = value.Scene.Layers.ToArray()
            };
            lock (settings)
            {
                settings.Scene = scene;
                if (nextLayout is not null)
                    settings.Layout = layout;
                settings.Lighting = lighting with
                {
                    Enabled = false
                };
                SaveSelection(lighting);
                settings.Save();
            }
        }
        finally { gate.Release(); Wake(); }
    }

    /// <summary>Stable device keys of the current output targets; null means every detected device.</summary>
    public string[]? SelectedKeys
    {
        get
        {
            var devices = current.Devices;
            if (devices is null)
                return null;
            var snapshot = deviceSnapshot;
            if (snapshot.Length == 0)
                lock (settings)
                    return settings.SelectedRgbKeys?.ToArray() ?? [];
            return snapshot.Where(d => devices.Contains(d.Id)).Select(d => d.Key).ToArray();
        }
    }
    public async Task SetLedColors(int deviceId, int[] leds, string? color)
    {
        await gate.WaitAsync();
        try
        {
            var d = Find(deviceId);
            ValidateSelection(d, leds);
            if (color is not null && !System.Text.RegularExpressions.Regex.IsMatch(color, "^#[0-9a-fA-F]{6}$"))
                throw new ArgumentException("Choose a valid LED color.");
            lock (settings)
            {
                if (!settings.LedOverrides.TryGetValue(d.Key, out var values))
                    settings.LedOverrides[d.Key] = values = [];
                foreach (int led in leds)
                {
                    if (color is null)
                        values.Remove(led);
                    else
                        values[led] = color.ToLowerInvariant();
                }
                settings.Save();
            }
            overrideColors.Remove(d.Key);
        }
        finally { gate.Release(); Wake(); }
    }
    public async Task Identify(int deviceId, int led)
    {
        await gate.WaitAsync();
        try
        {
            var d = Find(deviceId);
            ValidateSelection(d, [led]);
            if (!current.Enabled || current.Devices is not null && !current.Devices.Contains(deviceId))
                throw new ArgumentException("Apply lighting to this device before identifying an LED.");
            identify = (d.Key, led, DateTime.UtcNow.AddSeconds(3));
        }
        finally { gate.Release(); Wake(); }
    }
    public async Task Configure(int deviceId, int[] counts)
    {
        await gate.WaitAsync();
        try
        {
            if (counts is null)
                throw new ArgumentException("Provide an LED count for each zone.");
            if (current.Enabled)
                throw new ArgumentException("Pause lighting before changing an LED layout.");
            rgb.Configure(deviceId, counts);
            overrideColors.Clear();
            deviceSnapshot = rgb.Devices;
            points = LedMapping.Resolve(layout, deviceSnapshot);
            frames.Clear();
            baseFrames.Clear();
            smoothed.Clear();
            modeSet = false;
            renderPlan = null;
            identify = null;
        }
        finally { gate.Release(); Wake(); }
    }
    private RgbDevice Find(int id) => deviceSnapshot.FirstOrDefault(d => d.Id == id) ?? throw new ArgumentException("Device is no longer connected.");
    public static void ValidateSelection(RgbDevice d, int[]? leds)
    {
        if (leds is null || leds.Length == 0 || leds.Length > d.Leds || leds.Distinct().Count() != leds.Length || leds.Any(i => i < 0 || i >= d.Leds))
            throw new ArgumentException("Choose valid LED numbers for this device.");
    }
    public static void ValidateLighting(Lighting v)
    {
        if (v.Effect != "studio" && !EffectFields.Catalog.Any(e => e.Id == v.Effect))
            throw new ArgumentException("Unknown lighting effect.");
        if (!System.Text.RegularExpressions.Regex.IsMatch(v.Color ?? "", "^#[0-9a-fA-F]{6}$") || !float.IsFinite(v.Brightness) || v.Brightness is < 0 or > 100 || !float.IsFinite(v.Speed) || v.Speed is < 1 or > 100)
            throw new ArgumentException("Invalid effect settings.");
    }
    public async Task Apply(Lighting value)
    {
        ValidateLighting(value);
        await gate.WaitAsync();
        try
        {
            await SetLighting(value, value.Effect == "studio" ? scene : EffectFields.Legacy(value));
            lock (settings)
            {
                settings.Lighting = value with
                {
                    Enabled = false
                };
                SaveSelection(value);
                settings.Save();
            }
        }
        finally { gate.Release(); Wake(); }
    }
    private void SaveSelection(Lighting value)
    {
        settings.SelectedRgbKeys = value.Devices is null ? null : deviceSnapshot.Where(d => value.Devices.Contains(d.Id)).Select(d => d.Key).ToArray();
    }
    private void RestoreSelection()
    {
        lock (settings)
        {
            if (settings.SelectedRgbKeys is not null)
                current = current with
                {
                    Devices = deviceSnapshot.Where(d => settings.SelectedRgbKeys.Contains(d.Key)).Select(d => d.Id).ToArray()
                };
            else if (current.Devices is not null)
                current = current with
                {
                    Devices = []
                };
        }
    }
    private void RefreshDeviceBindings(RgbDevice[] discovered)
    {
        // Native discovery can migrate path-backed keys to serial-backed keys in settings.
        // Refresh the runtime layout before resolving positions, rather than keeping its stale copy.
        lock (settings)
            layout = settings.Layout;
        deviceSnapshot = discovered;
        RestoreSelection();
        points = LedMapping.Resolve(layout, deviceSnapshot);
        previewCache = null;
        modeSet = false;
        renderPlan = null;
    }
    private async Task SetLighting(Lighting value, SceneConfig targetScene)
    {
        if (value.Enabled && (!Connected || !deviceSnapshot.Any(d => d.Leds > 0 && (value.Devices == null || value.Devices.Contains(d.Id)))))
            throw new ArgumentException("Select a detected RGB device with configured LED counts first.");
        if (value.Devices is not null && value.Devices.Any(id => !deviceSnapshot.Any(d => d.Id == id)))
            throw new ArgumentException("A selected RGB device is not connected.");
        if (value.Enabled && EffectFields.Needs(targetScene, "screen") && targetScene.Monitor >= System.Windows.Forms.Screen.AllScreens.Length)
            throw new ArgumentException("The selected monitor is not connected.");
        if (identify is not null)
            await RestoreIdentifiedLed();
        bool needAudio = value.Enabled && value.Brightness > 0 && EffectFields.Needs(targetScene, "audio"), needScreen = value.Enabled && value.Brightness > 0 && EffectFields.Needs(targetScene, "screen");
        if (needAudio && audio is null)
        {
            try
            {
                audio = new AudioInputs();
            }
            catch (Exception ex) { throw new ArgumentException("PC audio capture unavailable: " + ex.Message); }
        }
        // Only change sampling demand once every check that can reject the request has passed.
        hardware.RequireLightingTemperature(value.Enabled && value.Brightness > 0 && EffectFields.Needs(targetScene, "temperature"));
        if (!needAudio)
        {
            audio?.Dispose();
            audio = null;
        }
        if (needScreen && screen is null)
            screen = new ScreenInputs();
        if (!needScreen)
        {
            screen?.Dispose();
            screen = null;
        }
        current = value;
        modeSet = false;
        renderPlan = null;
        smoothed.Clear();
        if (!value.Enabled)
        {
            inputs = new(0, [], 0, null, null);
            CaptureStatus = "Idle";
        }
    }
    protected override async Task ExecuteAsync(CancellationToken token)
    {
        var clock = Stopwatch.StartNew();
        double previous = 0;
        EventHandler<DeviceListChangedEventArgs> topology = (_, _) => { Interlocked.Exchange(ref topologyDirty, 1); Wake(); };
        DeviceList.Local.Changed += topology;
        try
        {
            while (!token.IsCancellationRequested)
            {
                var cycle = Stopwatch.GetTimestamp();
                var period = TimeSpan.FromSeconds(15);
                await gate.WaitAsync(token);
                try
                {
                    if (!rgb.Connected)
                    {
                        await rgb.Connect(token);
                        RefreshDeviceBindings(rgb.Devices);
                    }
                    await rgb.CheckConnection(token, Interlocked.Exchange(ref topologyDirty, 0) != 0);
                    Status = $"Native USB RGB · {deviceSnapshot.Length} devices";
                    var c = current;
                    double now = clock.Elapsed.TotalSeconds, dt = Math.Clamp(now - previous, .001, .5);
                    previous = now;
                    if (c.Enabled)
                    {
                        if (renderPlan is null)
                        {
                            renderScene = c.Effect == "studio" ? scene : EffectFields.Legacy(c);
                            renderDevices = deviceSnapshot.Where(d => d.Leds > 0 && (c.Devices == null || c.Devices.Contains(d.Id))).ToArray();
                            renderPlan = new SceneRenderer(renderScene, points, renderDevices);
                        }
                        var active = renderScene!;
                        period = LightingSchedule.Interval(c, active, identify is not null);
                        bool forceWrite = !modeSet;
                        if (!modeSet)
                        {
                            foreach (var d in renderDevices)
                                await rgb.Direct(d.Id, token);
                            modeSet = true;
                        }
                        var sound = audio?.Snapshot() ?? (0f, Array.Empty<float>(), 0f, Array.Empty<float>());
                        var display = screen?.Capture(active.Monitor, active.Region);
                        inputs = new(sound.Item1, sound.Item2, sound.Item3, display,
                            EffectFields.Needs(active, "temperature") ? hardware.Temperature() : null, sound.Item4);
                        var capture = audio is not null ? "PC audio · " + audio.Name : screen?.Status ?? "Procedural fields · no capture";
                        if (audio is not null && screen is not null)
                            capture += " · " + screen.Status;
                        CaptureStatus = capture;
                        var rendered = renderPlan.Render(now * c.Speed / 40, inputs, c.Brightness);
                        foreach (var d in renderDevices)
                        {
                            var colors = Smooth(d.Key, rendered[d.Key], active.Smoothing, dt);
                            Dictionary<int, uint>? overrides = null;
                            if (c.Effect != "studio" || active.HonorOverrides)
                            {
                                if (!overrideColors.TryGetValue(d.Key, out overrides))
                                {
                                    lock (settings)
                                        overrides = settings.LedOverrides.GetValueOrDefault(d.Key)?.ToDictionary(k => k.Key, k => LedFrame.ParseColor(k.Value)) ?? new();
                                    overrideColors[d.Key] = overrides;
                                }
                            }
                            LedFrame.ApplyPackedOverridesInPlace(colors, overrides, c.Brightness);
                            if (identify is { } target && target.Key == d.Key)
                            {
                                if (!baseFrames.TryGetValue(d.Key, out var saved) || saved.Length != colors.Length)
                                    baseFrames[d.Key] = saved = new uint[colors.Length];
                                colors.CopyTo(saved, 0);
                            }
                            if (identify is { } id && id.Key == d.Key && id.Until > DateTime.UtcNow && id.Led < colors.Length)
                                colors[id.Led] = (DateTime.UtcNow.Millisecond / 250) % 2 == 0 ? 0xFFFFFFu : 0;
                            if (frames.NeedsWrite(d.Key, colors, forceWrite))
                                await rgb.Colors(d.Id, colors, token);
                            frames.Publish(d.Key, colors);
                        }
                        if (identify is { } expired && expired.Until <= DateTime.UtcNow)
                        {
                            identify = null;
                            baseFrames.Clear();
                        }
                        OutputFps = period.TotalMilliseconds > 1000 ? 0 : OutputFps == 0 ? (float)(1 / dt) : OutputFps * .9f + (float)(1 / dt) * .1f;
                    }
                    else
                        OutputFps = 0;
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
                catch (Exception ex)
                {
                    Status = "Native RGB unavailable · " + ex.Message;
                    rgb.Dispose();
                    deviceSnapshot = [];
                    points = [];
                    current = current with
                    {
                        Enabled = false
                    };
                    StopInputs();
                    identify = null;
                    frames.Clear();
                    baseFrames.Clear();
                    smoothed.Clear();
                    period = TimeSpan.FromSeconds(15);
                }
                finally { gate.Release(); }
                var delay = period - Stopwatch.GetElapsedTime(cycle);
                if (delay > TimeSpan.Zero)
                    await changed.WaitAsync(delay, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            DeviceList.Local.Changed -= topology;
            try
            {
                if (identify is not null)
                    await RestoreIdentifiedLed();
            }
            catch { }
            StopInputs();
            hardware.RequireLightingTemperature(false);
            rgb.Dispose();
        }
    }
    private uint[] Smooth(string key, uint[] colors, float milliseconds, double dt)
    {
        if (!outputBuffers.TryGetValue(key, out var result) || result.Length != colors.Length)
            outputBuffers[key] = result = new uint[colors.Length];
        if (milliseconds <= 0)
        {
            smoothed.Remove(key);
            colors.CopyTo(result, 0);
            return result;
        }
        float alpha = 1 - MathF.Exp(-(float)(dt * 1000) / milliseconds);
        bool found = smoothed.TryGetValue(key, out var previous) && previous.Length == colors.Length;
        if (!found)
            previous = new Vector3[colors.Length];

        for (int i = 0; i < colors.Length; i++)
        {
            var v = new Vector3(colors[i] & 255, (colors[i] >> 8) & 255, (colors[i] >> 16) & 255) / 255;
            previous![i] = found ? Vector3.Lerp(previous[i], v, alpha) : v;
            result[i] = EffectFields.Pack(previous[i], 100);
        }
        smoothed[key] = previous!;
        return result;
    }
    private async Task RestoreIdentifiedLed()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        if (identify is { } id)
        {
            var d = deviceSnapshot.FirstOrDefault(d => d.Key == id.Key);
            if (d is not null && baseFrames.TryGetValue(d.Key, out var colors))
            {
                await rgb.Colors(d.Id, colors, timeout.Token);
                frames.Publish(d.Key, colors);
            }
        }
        identify = null;
    }
    private void StopInputs()
    {
        hardware.RequireLightingTemperature(false);
        audio?.Dispose();
        audio = null;
        screen?.Dispose();
        screen = null;
        inputs = new(0, [], 0, null, null);
        CaptureStatus = "Idle";
        OutputFps = 0;
    }
    private static string Hex(uint c) => $"#{c & 255:x2}{(c >> 8) & 255:x2}{(c >> 16) & 255:x2}";
}

// SPDX-License-Identifier: GPL-3.0-or-later
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Numerics;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using System.Drawing.Imaging;

namespace LumaFlow.Effects;

public sealed class AudioInputs : IDisposable
{
    private readonly MMDevice endpoint;
    private readonly WasapiLoopbackCapture capture;
    private readonly object gate = new();
    private readonly float[] fft = new float[1024];
    private int cursor;
    private readonly float[] nextBands = new float[24];
    private readonly SpectrumAnalyzer analyzer;
    private readonly AudioBandDynamics dynamics = new(24);
    private float[] bands = new float[24];
    private float level, beat, average;
    private DateTime updated;
    public string Name { get; }
    public AudioInputs()
    {
        using var devices = new MMDeviceEnumerator();
        endpoint = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        Name = endpoint.FriendlyName;
        capture = new WasapiLoopbackCapture(endpoint);
        analyzer = new SpectrumAnalyzer(capture.WaveFormat.SampleRate);
        try
        {
            capture.DataAvailable += OnData;
            capture.StartRecording();
        }
        catch { capture.Dispose(); endpoint.Dispose(); throw; }
    }
    private void OnData(object? sender, WaveInEventArgs e)
    {
        var format = capture.WaveFormat;
        int bytes = format.BitsPerSample / 8, channels = format.Channels;
        bool floating = format.Encoding == WaveFormatEncoding.IeeeFloat || format is WaveFormatExtensible ext && ext.SubFormat == new Guid("00000003-0000-0010-8000-00aa00389b71");
        if (bytes < 1 || channels < 1)
            return;
        lock (gate)
        {
            float peak = 0;
            for (int offset = 0; offset + bytes * channels <= e.BytesRecorded; offset += bytes * channels)
            {
                float sample = 0;
                for (int c = 0; c < channels; c++)
                {
                    int at = offset + c * bytes;
                    sample += floating && bytes == 4 ? BitConverter.ToSingle(e.Buffer, at) : bytes switch
                    {
                        2 => BitConverter.ToInt16(e.Buffer, at) / 32768f,
                        3 => ((e.Buffer[at] | e.Buffer[at + 1] << 8 | e.Buffer[at + 2] << 16) << 8 >> 8) / 8388608f,
                        4 => BitConverter.ToInt32(e.Buffer, at) / 2147483648f,
                        1 => (e.Buffer[at] - 128) / 128f,
                        _ => 0
                    };
                }
                sample /= channels;
                if (!float.IsFinite(sample))
                    sample = 0;
                peak = Math.Max(peak, Math.Abs(sample));
                fft[cursor] = sample;
                if (++cursor == fft.Length)
                {
                    cursor = 0;
                    analyzer.Analyze(fft, nextBands);
                    var next = nextBands;
                    dynamics.Update(next, (float)fft.Length / format.SampleRate);
                    for (int b = 0; b < bands.Length; b++)
                        bands[b] = Math.Max(next[b], bands[b] * .75f);
                }
            }
            level = Math.Max(peak, level * .75f);
            average = average * .95f + level * .05f;
            beat = Math.Clamp((level - average) * 8, 0, 1);
            updated = DateTime.UtcNow;
        }
    }
    public (float Level, float[] Bands, float Beat, float[] Changes) Snapshot()
    {
        lock (gate)
        {
            if (DateTime.UtcNow - updated > TimeSpan.FromMilliseconds(300))
                return (0, new float[bands.Length], 0, new float[bands.Length]);
            return (level, bands.ToArray(), beat, dynamics.Changes.ToArray());
        }
    }
    public void Dispose()
    {
        capture.DataAvailable -= OnData;
        try
        {
            capture.StopRecording();
        }
        catch { }
        capture.Dispose();
        endpoint.Dispose();
    }
}

public sealed class ScreenInputs : IDisposable
{

    private readonly Bitmap small = new(64, 36, PixelFormat.Format32bppArgb);
    private readonly byte[] pixels = new byte[64 * 36 * 4];
    private ScreenFrame? frame;
    private DateTime nextCapture;
    private int lastMonitor = -1;
    private CaptureRegion? lastRegion;
    public string Status { get; private set; } = "Screen capture idle";
    public ScreenFrame? Capture(int monitor, CaptureRegion? region)
    {
        if (DateTime.UtcNow < nextCapture && monitor == lastMonitor && region == lastRegion)
            return frame;
        nextCapture = DateTime.UtcNow.AddMilliseconds(100);
        lastMonitor = monitor;
        lastRegion = region;
        try
        {
            var displays = System.Windows.Forms.Screen.AllScreens;
            if (monitor >= displays.Length)
                throw new IOException("Selected monitor is not connected.");
            var bounds = displays[monitor].Bounds;
            var r = region ?? new();
            var crop = new Rectangle(bounds.X + (int)(r.X * bounds.Width), bounds.Y + (int)(r.Y * bounds.Height), Math.Max(1, (int)(r.Width * bounds.Width)), Math.Max(1, (int)(r.Height * bounds.Height)));
            DesktopSampler.Copy(crop, small);
            var colors = BitmapPixels.Read(small, pixels);
            frame = new(small.Width, small.Height, colors, DateTime.UtcNow);
            Status = $"Display {monitor + 1} · spatial color sampling · images stay on this PC";
            return frame;
        }
        catch (Exception ex) { Status = "Screen capture unavailable: " + ex.Message; if (frame is not null && DateTime.UtcNow - frame.Timestamp > TimeSpan.FromSeconds(2)) frame = null; return frame; }
    }
    public void Dispose()
    {

        small.Dispose();
        frame = null;
    }
}

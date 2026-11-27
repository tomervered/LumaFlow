// SPDX-License-Identifier: GPL-2.0-or-later
using HidSharp;
using System.Diagnostics;

namespace LumaFlow.NativeRgb;

public interface IHidTransport : IDisposable
{
    void Write(byte[] report);
    byte[] Exchange(byte[] report, Func<byte[], bool> match, int timeoutMs = 1200);
}

public sealed class HidTransport : IHidTransport
{
    private readonly HidStream stream;
    private readonly int inputLength;
    public HidTransport(HidDevice device)
    {
        stream = device.Open();
        stream.WriteTimeout = 1000;
        stream.ReadTimeout = 1200;
        inputLength = device.GetMaxInputReportLength();
    }
    public void Write(byte[] report) => stream.Write(report);
    public byte[] Exchange(byte[] report, Func<byte[], bool> match, int timeoutMs = 1200)
    {
        Write(report);
        var clock = Stopwatch.StartNew();
        while (clock.ElapsedMilliseconds < timeoutMs)
        {
            stream.ReadTimeout = Math.Max(1, timeoutMs - (int)clock.ElapsedMilliseconds);
            var reply = new byte[inputLength];
            var count = stream.Read(reply);
            if (count <= 0)
                throw new IOException("The RGB device disconnected.");
            if (count != reply.Length)
                Array.Resize(ref reply, count);
            if (match(reply))
                return reply;
        }
        throw new TimeoutException("No matching response from the RGB controller.");
    }
    public void Dispose() => stream.Dispose();
}

public record RgbZone(int Index, string Name, int Count, int Offset, bool Configurable, string CountSource = "device");
public record RgbDevice(int Id, string Key, string Name, string Vendor, int Leds, string[] Zones, string[] Modes, bool Direct, RgbZone[] ZoneDetails, string Firmware);

public interface INativeRgbDevice : IDisposable
{
    RgbDevice Info
    {
        get;
    }
    string Path
    {
        get;
    }
    void BeginDirect();
    void WriteColors(uint[] colors);
    void Configure(int[] counts);
}

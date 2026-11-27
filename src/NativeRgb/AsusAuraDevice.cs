// SPDX-License-Identifier: GPL-2.0-or-later
// Port of OpenRGB AsusAuraUSBController / AsusAuraMainboardController.
// Original driver: Martin Hartl (inlart), 2020; OpenRGB contributors.
// Pinned upstream source and full license: ../../vendor/OpenRGB/.
using System.Text;

namespace LumaFlow.NativeRgb;

public sealed class AsusAuraDevice : INativeRgbDevice
{
    private readonly IHidTransport transport;
    private readonly List<(byte Effect, byte Direct, int Fixed)> channels = [];
    private int[] counts;
    private bool configured;
    public RgbDevice Info
    {
        get; private set;
    }
    public string Path
    {
        get;
    }
    public AsusAuraDevice(int id, string key, string path, string name, IHidTransport transport, int[]? savedCounts)
    {
        this.transport = transport;
        Path = path;
        var firmwareReply = transport.Exchange(Command(0x82), b => b.Length >= 18 && b[0] == 0xEC && b[1] == 0x02);
        var firmware = Encoding.ASCII.GetString(firmwareReply, 2, 16).TrimEnd('\0');
        var reply = transport.Exchange(Command(0xB0), b => b.Length >= 64 && b[0] == 0xEC && b[1] == 0x30);
        var config = reply.AsSpan(4, 60);
        int fixedLeds = config[0x1B], addressable = config[2];
        if (fixedLeds > 20 || addressable > 8 || fixedLeds + addressable == 0)
            throw new IOException("Unsupported ASUS controller configuration.");
        if (fixedLeds > 0)
            channels.Add((0, 4, fixedLeds));
        for (int i = 0; i < addressable; i++)
            channels.Add(((byte)channels.Count, (byte)i, 0));
        counts = channels.Select(c => c.Fixed).ToArray();
        Info = new(id, key, name, "ASUS", 0, [], ["Direct"], true, [], firmware);
        if (savedCounts is not null && savedCounts.Length == counts.Length)
            Configure(savedCounts);
        else
            UpdateInfo();
    }
    public static byte[] Command(byte command)
    {
        var p = new byte[65];
        p[0] = 0xEC;
        p[1] = command;
        return p;
    }
    public void Configure(int[] values)
    {
        if (values.Length != channels.Count || values.Where((c, i) => c < 0 || c > 500 || (channels[i].Fixed > 0 && c != channels[i].Fixed)).Any())
            throw new ArgumentException("ASUS headers support 0–500 LEDs; fixed onboard LED counts cannot change.");
        counts = values.ToArray();
        configured = true;
        UpdateInfo();
    }
    private void UpdateInfo()
    {
        int offset = 0, header = 1;
        var zones = new List<RgbZone>();
        for (int i = 0; i < channels.Count; i++)
        {
            bool configurable = channels[i].Fixed == 0;
            var name = configurable ? "ARGB header " + header++ : "Motherboard lighting";
            zones.Add(new(i, name, counts[i], offset, configurable, configurable ? configured ? "configured" : "unknown" : "device"));
            offset += counts[i];
        }
        Info = Info with
        {
            Leds = offset,
            Zones = zones.Select(z => z.Name).ToArray(),
            ZoneDetails = zones.ToArray()
        };
    }
    public void BeginDirect()
    {
        // Volatile Gen1/direct commands only. Never issue flash/commit (0x3F).
        var gen1 = Command(0x52);
        gen1[2] = 0x53;
        gen1[4] = 1;
        transport.Write(gen1);
        for (int i = 0; i < channels.Count; i++)
            if (counts[i] > 0)
            {
                var p = Command(0x35);
                p[2] = channels[i].Effect;
                p[5] = 0xFF;
                transport.Write(p);
            }
    }
    public static IEnumerable<byte[]> ColorPackets(byte channel, uint[] colors)
    {
        if (channel > 8 || colors.Length > 500)
            throw new ArgumentException("ASUS channel or LED count is outside its bounds.");
        for (int offset = 0; offset < colors.Length; offset += 20)
        {
            int length = Math.Min(20, colors.Length - offset);
            var p = Command(0x40);
            p[2] = (byte)(channel | (offset >= 256 ? 0x10 : 0) | (offset + length == colors.Length ? 0x80 : 0));
            p[3] = (byte)(offset & 255);
            p[4] = (byte)length;
            for (int i = 0; i < length; i++)
            {
                var color = colors[offset + i];
                p[5 + i * 3] = (byte)color;
                p[6 + i * 3] = (byte)(color >> 8);
                p[7 + i * 3] = (byte)(color >> 16);
            }
            yield return p;
        }
    }
    public void WriteColors(uint[] colors)
    {
        if (colors.Length != Info.Leds)
            throw new ArgumentException("LED frame length does not match the configured layout.");
        foreach (var zone in Info.ZoneDetails)
            foreach (var packet in ColorPackets(channels[zone.Index].Direct, colors.AsSpan(zone.Offset, zone.Count).ToArray()))
                transport.Write(packet);
    }
    public void Dispose() => transport.Dispose();
}

// SPDX-License-Identifier: GPL-2.0-or-later
// Adapted from OpenRGB LogitechProtocolCommon / LogitechGLightsyncController.
// Original authors include Chris M (Dr_No), TheRogueZeta and OpenRGB contributors.
namespace LumaFlow.NativeRgb;

public sealed class LogitechG502Device : INativeRgbDevice
{
    private readonly IHidTransport transport;
    private readonly byte feature;
    private readonly byte[] zoneIds;
    private readonly byte[] staticModes;
    public RgbDevice Info
    {
        get;
    }
    public string Path
    {
        get;
    }
    public LogitechG502Device(int id, string key, string path, string name, IHidTransport transport)
    {
        this.transport = transport;
        Path = path;
        // HID++ 2.0 ROOT.getFeature(0x8070), long report, application ID 0xA.
        var root = Packet(0, 0x0A);
        root[4] = 0x80;
        root[5] = 0x70;
        feature = Exchange(root)[4];
        if (feature == 0)
            throw new IOException("This mouse does not expose HID++ RGB feature 0x8070.");
        var summary = Exchange(Packet(feature, 0x0A));
        int count = summary[4];
        if (count < 1 || count > 8)
            throw new IOException("Unexpected Logitech RGB zone count.");
        zoneIds = new byte[count];
        staticModes = new byte[count];
        var zones = new List<RgbZone>();
        for (int i = 0; i < count; i++)
        {
            var query = Packet(feature, 0x1A);
            query[4] = (byte)i;
            var z = Exchange(query);
            zoneIds[i] = z[4];
            int location = (z[5] << 8) | z[6];
            int modes = z[7];
            if (modes < 1 || modes > 32)
                throw new IOException("Invalid Logitech lighting effect count.");
            bool found = false;
            for (int m = 0; m < modes; m++)
            {
                var q = Packet(feature, 0x2A);
                q[4] = zoneIds[i];
                q[5] = (byte)m;
                var fx = Exchange(q);
                if (((fx[6] << 8) | fx[7]) == 1)
                {
                    staticModes[i] = (byte)m;
                    found = true;
                    break;
                }
            }
            if (!found)
                throw new IOException("This Logitech zone has no static color effect.");
            string zoneName = location switch
            {
                1 => "Primary lighting",
                2 => "Logo",
                _ => "Lighting zone " + (i + 1)
            };
            zones.Add(new(i, zoneName, 1, i, false));
        }
        Info = new(id, key, name, "Logitech", count, zones.Select(z => z.Name).ToArray(), ["Direct"], true, zones.ToArray(), "HID++ RGB 0x8070");
    }
    public static byte[] Packet(byte feature, byte command)
    {
        var p = new byte[20];
        p[0] = 0x11;
        p[1] = 0xFF;
        p[2] = feature;
        p[3] = command;
        return p;
    }
    private byte[] Exchange(byte[] p)
    {
        var reply = transport.Exchange(p, b => b.Length == 20 && b[0] == 0x11 && b[1] == 0xFF && ((b[2] == p[2] && b[3] == p[3]) || (b[2] == 0xFF && b[3] == p[2] && b[4] == p[3])));
        if (reply[2] == 0xFF)
            throw new IOException("Logitech rejected an RGB command (HID++ error " + reply[5] + ").");
        return reply;
    }
    public void BeginDirect()
    {
        var p = Packet(feature, 0x8A);
        p[4] = p[5] = 1;
        Exchange(p);
    }
    public static byte[] ColorPacket(byte feature, byte zone, byte mode, uint color)
    {
        var p = Packet(feature, 0x3A);
        p[4] = zone;
        p[5] = mode;
        p[6] = (byte)color;
        p[7] = (byte)(color >> 8);
        p[8] = (byte)(color >> 16);
        return p;
    }
    public void WriteColors(uint[] colors)
    {
        if (colors.Length != Info.Leds)
            throw new ArgumentException("Logitech LED frame has the wrong length.");
        for (int i = 0; i < colors.Length; i++)
            Exchange(ColorPacket(feature, zoneIds[i], staticModes[i], colors[i]));
    }
    public void Configure(int[] counts)
    {
        if (counts.Length != zoneIds.Length || counts.Any(c => c != 1))
            throw new ArgumentException("Each Logitech lighting zone has one independently controllable color.");
    }
    public void Dispose() => transport.Dispose();
}

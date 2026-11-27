using System.Security.Cryptography;
using System.Text;

namespace LumaFlow.NativeRgb;

public static class NativeDeviceIdentity
{
    public static string Key(int vendor, int product, string? serial, string path)
    {
        // A serial-less device remains topology-bound; require rebinding after a USB move.
        var identity = string.IsNullOrWhiteSpace(serial) ? path : "serial:" + serial.Trim();
        return $"{vendor:x4}-{product:x4}-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity))).ToLowerInvariant()[..16];
    }
}

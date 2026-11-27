using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace LumaFlow;

public static class LocalNetwork
{
    public sealed record Snapshot(IPAddress[] Addresses, string[] Text);
    private static readonly object Gate = new();
    private static Snapshot cached = new([], []);
    private static DateTime next;

    public static bool IsPrivate(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork)
            return false;
        var bytes = address.GetAddressBytes();
        return bytes[0] == 10 || bytes[0] == 192 && bytes[1] == 168 || bytes[0] == 172 && bytes[1] is >= 16 and <= 31;
    }

    public static Snapshot Current
    {
        get
        {
            lock (Gate)
            {
                if (DateTime.UtcNow >= next)
                {
                    var addresses = NetworkInterface.GetAllNetworkInterfaces()
                        .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211)
                        .SelectMany(n => n.GetIPProperties().UnicastAddresses)
                        .Select(a => a.Address).Where(IsPrivate).Distinct().ToArray();
                    cached = new(addresses, addresses.Select(a => a.ToString()).ToArray());
                    next = DateTime.UtcNow.AddSeconds(5);
                }
                return cached;
            }
        }
    }
}

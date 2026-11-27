// SPDX-License-Identifier: GPL-2.0-or-later
using HidSharp;
using System.Security.Cryptography;
using System.Text;

namespace LumaFlow.NativeRgb;

public sealed class NativeRgbEngine(Settings settings) : IDisposable
{
    private readonly Dictionary<int, INativeRgbDevice> devices = [];
    private FileStream? ownership;
    private Semaphore? globalOwnership;
    private bool ownsGlobal;
    private DateTime nextDiscoveryCheck;
    private string[] knownPaths = [];
    public RgbDevice[] Devices => devices.Values.Select(d => d.Info).ToArray();
    public bool Connected => devices.Count > 0;
    public string[] Errors { get; private set; } = [];
    private string Key(HidDevice d)
    {
        string? serial = null;
        try
        {
            serial = d.GetSerialNumber();
        }
        catch { }
        var key = NativeDeviceIdentity.Key(d.VendorID, d.ProductID, serial, d.DevicePath);
        var previous = NativeDeviceIdentity.Key(d.VendorID, d.ProductID, null, d.DevicePath);
        if (key != previous)
            lock (settings)
            {
                if (!settings.RgbZoneCounts.ContainsKey(key) && settings.RgbZoneCounts.Remove(previous, out var counts))
                    settings.RgbZoneCounts[key] = counts;
                if (!settings.LedOverrides.ContainsKey(key) && settings.LedOverrides.Remove(previous, out var colors))
                    settings.LedOverrides[key] = colors;
                settings.Layout = settings.Layout with
                {
                    Groups = settings.Layout.Groups.Select(g => g.DeviceKey == previous ? g with { DeviceKey = key } : g).ToArray()
                };
                if (settings.SelectedRgbKeys is not null)
                    settings.SelectedRgbKeys = settings.SelectedRgbKeys.Select(k => k == previous ? key : k).ToArray();
                settings.Save();
            }
        return key;
    }
    private static bool Supported(HidDevice d) => d.VendorID == 0x0B05 && d.ProductID == 0x19AF || d.VendorID == 0x046D && d.ProductID == 0xC08B;
    public Task Connect(CancellationToken token)
    {
        Dispose();
        token.ThrowIfCancellationRequested();
        if (System.Diagnostics.Process.GetProcessesByName("OpenRGB").Length > 0)
            throw new IOException("Exit other RGB controllers to let LumaFlow access the USB devices directly.");
        globalOwnership = new Semaphore(1, 1, @"Global\LumaFlow.NativeRgb");
        ownsGlobal = globalOwnership.WaitOne(0);
        if (!ownsGlobal)
        {
            globalOwnership.Dispose();
            globalOwnership = null;
            throw new IOException("Another user or process owns LumaFlow RGB control.");
        }
        try
        {
            ownership = new FileStream(System.IO.Path.Combine(settings.StorageDirectory, "native-rgb.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException) { throw new IOException("Another LumaFlow instance owns the RGB hardware."); }
        var errors = new List<string>();
        var all = DeviceList.Local.GetHidDevices().ToArray();
        foreach (var d in all.Where(d => d.VendorID == 0x0B05 && d.ProductID == 0x19AF && HasUsage(d, 0xFF7200A1)))
        {
            IHidTransport? transport = null;
            try
            {
                transport = new HidTransport(d);
                var key = Key(d);
                int[]? counts;
                lock (settings)
                    counts = settings.RgbZoneCounts.GetValueOrDefault(key);
                var controller = new AsusAuraDevice(devices.Count, key, d.DevicePath, "ASUS Aura USB controller", transport, counts);
                devices.Add(controller.Info.Id, controller);
            }
            catch (Exception ex) { transport?.Dispose(); errors.Add("ASUS: " + ex.Message); }
        }
        foreach (var d in all.Where(d => d.VendorID == 0x046D && d.ProductID == 0xC08B && HasUsage(d, 0xFF000002) && d.DevicePath.Contains("mi_01", StringComparison.OrdinalIgnoreCase)))
        {
            IHidTransport? transport = null;
            try
            {
                transport = new HidTransport(d);
                var controller = new LogitechG502Device(devices.Count, Key(d), d.DevicePath, d.GetProductName(), transport);
                devices.Add(controller.Info.Id, controller);
            }
            catch (Exception ex) { transport?.Dispose(); errors.Add("Logitech: " + ex.Message); }
        }
        knownPaths = all.Where(Supported).Select(d => d.DevicePath).OrderBy(p => p, StringComparer.Ordinal).ToArray();
        nextDiscoveryCheck = DateTime.UtcNow.AddSeconds(2);
        Errors = errors.ToArray();
        if (devices.Count == 0)
        {
            Dispose();
            throw new IOException(errors.Count > 0 ? string.Join("; ", errors) : "No supported native RGB devices found.");
        }
        return Task.CompletedTask;
    }
    private static bool HasUsage(HidDevice d, uint usage)
    {
        try
        {
            return d.GetReportDescriptor().DeviceItems.Any(item => item.Usages.GetAllValues().Contains(usage));
        }
        catch { return false; }
    }
    public Task CheckConnection(CancellationToken token, bool force = false)
    {
        token.ThrowIfCancellationRequested();
        if (!force && DateTime.UtcNow < nextDiscoveryCheck)
            return Task.CompletedTask;
        nextDiscoveryCheck = DateTime.UtcNow.AddSeconds(2);
        var paths = DeviceList.Local.GetHidDevices().Where(Supported).Select(d => d.DevicePath).OrderBy(p => p, StringComparer.Ordinal).ToArray();
        if (!paths.SequenceEqual(knownPaths))
            throw new IOException("USB devices changed. Rediscovering RGB hardware before further writes.");
        return Task.CompletedTask;
    }
    public Task Direct(int id, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Get(id).BeginDirect();
        return Task.CompletedTask;
    }
    public Task Colors(int id, uint[] colors, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Get(id).WriteColors(colors);
        return Task.CompletedTask;
    }
    public void Configure(int id, int[] counts)
    {
        var d = Get(id);
        var before = d.Info.ZoneDetails;
        d.Configure(counts);
        lock (settings)
        {
            settings.RgbZoneCounts[d.Info.Key] = counts.ToArray();
            settings.LedOverrides[d.Info.Key] = LedFrame.RemapOverrides(before, d.Info.ZoneDetails, settings.LedOverrides.GetValueOrDefault(d.Info.Key));
            settings.Save();
        }
    }
    private INativeRgbDevice Get(int id) => devices.GetValueOrDefault(id) ?? throw new ArgumentException("That native RGB device is no longer connected.");
    public void Dispose()
    {
        foreach (var d in devices.Values)
            d.Dispose();
        devices.Clear();
        ownership?.Dispose();
        ownership = null;
        if (ownsGlobal)
        {
            globalOwnership?.Release();
            ownsGlobal = false;
        }
        globalOwnership?.Dispose();
        globalOwnership = null;
    }
}

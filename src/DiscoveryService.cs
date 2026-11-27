using LumaFlow.Configuration;
using Makaretu.Dns;

namespace LumaFlow;

public sealed class DiscoveryService(AppOptions options) : BackgroundService
{
    public static string Hostname { get; } = "lumaflow-" + System.Text.RegularExpressions.Regex.Replace(Environment.MachineName.ToLowerInvariant(), "[^a-z0-9-]", "-")[..Math.Min(40, Environment.MachineName.Length)] + ".local";
    public string Status { get; private set; } = "Starting local discovery";

    protected override async Task ExecuteAsync(CancellationToken token)
    {
        if (!options.LanEnabled)
        {
            Status = "Local access only";
            return;
        }
        while (!token.IsCancellationRequested)
        {
            ServiceDiscovery? discovery = null;
            ServiceProfile? profile = null;
            try
            {
                discovery = new ServiceDiscovery();
                string? previous = null;
                while (!token.IsCancellationRequested)
                {
                    var addresses = LocalNetwork.Current.Addresses;
                    var signature = string.Join(",", addresses.Select(a => a.ToString()));
                    if (signature != previous)
                    {
                        if (profile is not null)
                            discovery.Unadvertise(profile);
                        profile = null;
                        if (addresses.Length > 0)
                        {
                            profile = new ServiceProfile("LumaFlow-" + Environment.MachineName, "_http._tcp", (ushort)options.Port, addresses);
                            var oldHost = profile.HostName;
                            profile.HostName = Hostname;
                            foreach (var record in profile.Resources)
                            {
                                if (record.Name == oldHost)
                                    record.Name = profile.HostName;
                                if (record is SRVRecord srv)
                                    srv.Target = profile.HostName;
                            }
                            profile.AddProperty("path", "/");
                            profile.AddProperty("app", "LumaFlow");
                            discovery.Advertise(profile);
                        }
                        previous = signature;
                    }
                    if (profile is not null)
                        discovery.Announce(profile);
                    Status = profile is null ? "No private LAN interface available" : "Advertising " + Hostname;
                    await Task.Delay(TimeSpan.FromSeconds(30), token);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
            catch (Exception ex) { Status = "Discovery unavailable; retrying: " + ex.Message; }
            finally
            {
                try
                {
                    if (profile is not null)
                        discovery?.Unadvertise(profile);
                }
                catch { }
                discovery?.Dispose();
            }
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(30), token);
            }
            catch (OperationCanceledException) { return; }
        }
    }
}
